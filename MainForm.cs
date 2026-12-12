using System;
using System.Drawing;
using System.IO.Ports;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace Invernadero
{
    public class MainForm : Form
    {
        // Cambia aquí el nombre de la mascota / del programa
        const string NombreApp = "ANFIBIA";
        const string SubNombre = "greenhouse";

        // ---------- Perfiles predeterminados ----------
        // Orden de Defaults: { tempMax °C, humMin %, luzMin %, horaOn, horaOff, riego s }
        // Son valores de partida: conviene ajustarlos según la variedad y el clima.
        class Preset
        {
            public string Name;
            public PlantKind Plant;
            public int[] Defaults;

            public string Subtitle
            {
                get
                {
                    if (Defaults == null) return "Define tus valores";
                    int h = ((Defaults[4] - Defaults[3]) + 24) % 24;
                    if (h == 0) h = 24;
                    return "Máx " + Defaults[0] + " °C · " + h + " h de luz";
                }
            }
        }

        readonly Preset[] presets =
        {
            new Preset { Name = "Jitomate",      Plant = PlantKind.Jitomate,  Defaults = new[] { 28, 60, 50, 6, 20, 30 } },
            new Preset { Name = "Orquídea",      Plant = PlantKind.Orquidea,  Defaults = new[] { 28, 55, 30, 7, 19, 10 } },
            new Preset { Name = "Personalizado", Plant = PlantKind.None,      Defaults = null },
        };

        // Valores iniciales (los mismos que el firmware) y "Restablecer"
        static readonly int[] Inicio = { 30, 50, 30, 6, 20, 30 };

        // ---------- Controles ----------
        BackdropPanel bg;
        SensorCard cTemp, cHum, cLux;
        LevelCard cNivel;
        PlantStage stage;
        ParamSlider sTemp, sHum, sLux, sOn, sOff, sRiego;
        ActuatorTile tFan, tRiego, tUv;
        GreenButton btnSave, btnReset, btnConnect, btnRefresh, btnAuto;
        PortPicker cmbPort;
        readonly System.Collections.Generic.List<PresetCard> presetCards = new System.Collections.Generic.List<PresetCard>();

        // ---------- Conexión ----------
        SerialLink link;
        const int Baudios = 9600;
        readonly Timer watchdog = new Timer { Interval = 1000 };
        DateTime lastRx = DateTime.Now, lastClock = DateTime.Now;
        bool alive = true;

        // ---------- Estado para la mascota ----------
        bool dhtOk = true, nivelCrit, ventOn, bombaOn, uvOn;

        // ---------- Modo demo (solo mientras no haya conexión) ----------
        readonly Random rnd = new Random();
        readonly Timer demo = new Timer { Interval = 1500 };
        double temp = 24.5, hum = 62, lux = 55;

        // =====================================================
        public MainForm()
        {
            AppSettings.Load();

            Text = NombreApp + " " + SubNombre;
            ClientSize = new Size(1088, 712);
            BackColor = Theme.BgBottom;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            link = new SerialLink();
            BuildUi();
            WireLink();
            RefreshPorts();

            int idx;
            if (!int.TryParse(AppSettings.Get("Perfil", "0"), out idx) || idx < 0 || idx >= presets.Length) idx = 0;
            SelectPreset(idx, false);

            demo.Tick += (s, e) => SimulateStep();
            demo.Start();
            watchdog.Tick += (s, e) => WatchdogTick();
            watchdog.Start();

            SetStatus("MODO DEMO · SIN CONEXIÓN", Theme.Amber);
            ActualizarMascota();

            FormClosing += (s, e) => { demo.Stop(); watchdog.Stop(); link.Dispose(); };
        }

        // =====================================================
        // INTERFAZ
        // =====================================================
        void BuildUi()
        {
            bg = new BackdropPanel { Dock = DockStyle.Fill, NameBold = NombreApp, NameLight = SubNombre };
            Controls.Add(bg);

            // ----- Sensores siempre visibles -----
            cTemp = new SensorCard { Title = "Temperatura", Unit = "°C", Min = 0, Max = 50, Decimals = 1, Kind = SensorKind.Temp, Accent = Theme.Amber, Bounds = new Rectangle(24, 108, 248, 124) };
            cHum  = new SensorCard { Title = "Humedad", Unit = "%", Min = 0, Max = 100, Decimals = 0, Kind = SensorKind.Humidity, Accent = Theme.Aqua, Bounds = new Rectangle(288, 108, 248, 124) };
            cLux  = new SensorCard { Title = "Luz", Unit = "%", Min = 0, Max = 100, Decimals = 0, Kind = SensorKind.Light, Accent = Theme.Lime, Bounds = new Rectangle(552, 108, 248, 124) };
            cNivel = new LevelCard { Bounds = new Rectangle(816, 108, 248, 124) };
            bg.Controls.Add(cTemp); bg.Controls.Add(cHum); bg.Controls.Add(cLux); bg.Controls.Add(cNivel);
            cTemp.Seed(temp); cHum.Seed(hum); cLux.Seed(lux);
            for (int i = 0; i < 20; i++) JitterValues();
            cNivel.Clicked += (s, e) => DemoToggleNivel();

            // ----- Conexión -----
            var cardConn = new CardPanel { Title = "Conexión", Bounds = new Rectangle(24, 248, 260, 148) };
            bg.Controls.Add(cardConn);
            cmbPort = new PortPicker { Bounds = new Rectangle(16, 40, 176, 32) };
            cardConn.Controls.Add(cmbPort);
            btnRefresh = new GreenButton { Text = "↻", Secondary = true, Bounds = new Rectangle(200, 40, 44, 32) };
            btnRefresh.Click += (s, e) => RefreshPorts();
            btnConnect = new GreenButton { Text = "CONECTAR", Bounds = new Rectangle(16, 86, 228, 44) };
            btnConnect.Click += (s, e) => ToggleConnection();
            cardConn.Controls.Add(btnRefresh);
            cardConn.Controls.Add(btnConnect);

            // ----- Perfiles -----
            var cardPresets = new CardPanel { Title = "Plantas predeterminadas", Bounds = new Rectangle(24, 412, 260, 284) };
            bg.Controls.Add(cardPresets);
            for (int i = 0; i < presets.Length; i++)
            {
                int idx = i;
                var pc = new PresetCard
                {
                    Title = presets[i].Name,
                    Subtitle = presets[i].Subtitle,
                    Kind = presets[i].Plant,
                    Bounds = new Rectangle(16, 44 + i * 76, 228, 68)
                };
                pc.Chosen += (s, e) => SelectPreset(idx, true);
                presetCards.Add(pc);
                cardPresets.Controls.Add(pc);
            }

            // ----- Parámetros -----
            stage = new PlantStage { Bounds = new Rectangle(300, 248, 500, 448) };
            bg.Controls.Add(stage);

            sTemp  = MakeSlider("Temperatura máxima (ventilador)", 10, 45, 1, Inicio[0], v => v + " °C", 0);
            sHum   = MakeSlider("Humedad mínima (regadera)", 10, 95, 1, Inicio[1], v => v + " %", 1);
            sLux   = MakeSlider("Luz mínima (lámpara UV)", 0, 100, 5, Inicio[2], v => v + " %", 2);
            sOn    = MakeSlider("Luz programada: encendido", 0, 23, 1, Inicio[3], v => v.ToString("00") + ":00", 3);
            sOff   = MakeSlider("Luz programada: apagado", 0, 23, 1, Inicio[4], v => v.ToString("00") + ":00", 4);
            sRiego = MakeSlider("Duración del riego", 5, 120, 5, Inicio[5], v => v + " s", 5);

            btnSave = new GreenButton { Text = "GUARDAR PROGRAMA", Bounds = new Rectangle(22, 390, 200, 44) };
            btnSave.Click += (s, e) => GuardarPrograma();
            btnReset = new GreenButton { Text = "RESTABLECER", Secondary = true, Bounds = new Rectangle(232, 390, 140, 44) };
            btnReset.Click += (s, e) => { ApplyToSliders(Inicio); stage.ShowToast("Valores restablecidos"); };
            stage.Controls.Add(btnSave);
            stage.Controls.Add(btnReset);

            // ----- Control manual -----
            var cardAct = new CardPanel { Title = "Control manual", Bounds = new Rectangle(816, 248, 248, 448) };
            bg.Controls.Add(cardAct);
            tFan   = MakeTile("Ventilador", ActuatorKind.Fan, Theme.Lime, 0, cardAct, "F");
            tRiego = MakeTile("Regadera", ActuatorKind.Sprinkler, Theme.Aqua, 1, cardAct, "R");
            tUv    = MakeTile("Lámpara UV", ActuatorKind.Uv, Theme.Lilac, 2, cardAct, "U");
            btnAuto = new GreenButton { Text = "VOLVER A AUTOMÁTICO", Secondary = true, Bounds = new Rectangle(18, 380, 212, 40), Font = Theme.F(9f, FontStyle.Bold) };
            btnAuto.Click += (s, e) => VolverAutomatico();
            cardAct.Controls.Add(btnAuto);
        }

        ParamSlider MakeSlider(string title, int min, int max, int step, int val, Func<int, string> fmt, int row)
        {
            var s = new ParamSlider
            {
                Title = title, Min = min, Max = max, Step_ = step, Format = fmt,
                Bounds = new Rectangle(22, 46 + row * 56, 340, 48)
            };
            s.Value = val;
            stage.Controls.Add(s);
            return s;
        }

        ActuatorTile MakeTile(string title, ActuatorKind kind, Color accent, int row, Control parent, string id)
        {
            var tile = new ActuatorTile
            {
                Title = title, Kind = kind, Accent = accent,
                Bounds = new Rectangle(18, 44 + row * 110, 212, 100)
            };
            tile.Clicked += (s, e) => TileClicked(tile, title, id);
            parent.Controls.Add(tile);
            return tile;
        }

        void SetStatus(string text, Color c)
        {
            bg.StatusText = text;
            bg.StatusColor = c;
        }

        // =====================================================
        // CONEXIÓN CON EL PIC
        // =====================================================
        void WireLink()
        {
            link.DatosRecibidos += OnDatos;
            link.ParametrosRecibidos += OnParametros;
            link.NivelCambio += crit =>
            {
                nivelCrit = crit;
                cNivel.Critical = crit;
                stage.ShowToast(crit ? "Nivel de agua crítico" : "Nivel de agua recuperado");
                ActualizarMascota();
            };
            link.ErrorDelPic += code =>
            {
                if (code == "NIVEL") stage.ShowToast("Sin agua: la bomba no se enciende");
                else stage.ShowToast("El PIC no entendió la orden (" + code + ")");
                link.PedirDatos();   // vuelve a sincronizar el estado real
            };
            link.ConexionPerdida += msg =>
            {
                SetConnectedUi(false);
                StartDemo();
                stage.ShowToast("Se perdió la conexión");
            };
        }

        void RefreshPorts()
        {
            string previous = cmbPort.SelectedItem as string;
            if (previous == null) previous = AppSettings.Get("Puerto", "");
            string[] names = SerialPort.GetPortNames();
            Array.Sort(names, (a, b) =>
            {
                int na, nb;
                int.TryParse(a.Replace("COM", ""), out na);
                int.TryParse(b.Replace("COM", ""), out nb);
                return na.CompareTo(nb);
            });
            cmbPort.SetItems(names);
            if (previous != null && cmbPort.Items.Contains(previous)) cmbPort.SelectedItem = previous;
            else if (cmbPort.Items.Count > 0) cmbPort.SelectedIndex = 0;
        }

        void ToggleConnection()
        {
            if (link.EstaAbierto)
            {
                link.Cerrar();
                SetConnectedUi(false);
                StartDemo();
                stage.ShowToast("Desconectado");
                return;
            }

            if (cmbPort.SelectedItem == null)
            {
                stage.ShowToast("No hay puertos COM disponibles");
                return;
            }

            string name = cmbPort.SelectedItem.ToString();
            try
            {
                link.Abrir(name, Baudios);
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo abrir " + name + ":\n" + ex.Message,
                                NombreApp, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            AppSettings.Set("Puerto", name);
            demo.Stop();
            SetConnectedUi(true);
            lastRx = DateTime.Now;
            alive = true;
            SetStatus("CONECTANDO · " + name, Theme.Amber);

            // Sincroniza: hora del PC, parámetros y datos actuales del PIC
            link.EnviarHora(DateTime.Now);
            lastClock = DateTime.Now;
            link.PedirParametros();
            link.PedirDatos();
            ActualizarMascota();
        }

        void SetConnectedUi(bool on)
        {
            btnConnect.Text = on ? "DESCONECTAR" : "CONECTAR";
            btnConnect.Secondary = on;
            btnConnect.Invalidate();
            cmbPort.Enabled = !on;
            btnRefresh.Enabled = !on;
            if (!on) SetStatus("MODO DEMO · SIN CONEXIÓN", Theme.Amber);
        }

        void StartDemo()
        {
            alive = true;
            dhtOk = true;
            cHum.Invalid = false;
            demo.Start();
            ActualizarMascota();
        }

        void WatchdogTick()
        {
            if (!link.EstaAbierto) return;

            if (alive && (DateTime.Now - lastRx).TotalSeconds > 7)
            {
                alive = false;
                SetStatus("SIN RESPUESTA", Theme.Amber);
                ActualizarMascota();
            }

            // El oscilador del PIC se desvía un poco: se reenvía la hora cada 30 minutos
            if ((DateTime.Now - lastClock).TotalMinutes >= 30)
            {
                link.EnviarHora(DateTime.Now);
                lastClock = DateTime.Now;
            }
        }

        // ---------- Datos que llegan del PIC ----------
        void OnDatos(Telemetria t)
        {
            lastRx = DateTime.Now;
            alive = true;
            dhtOk = t.DhtOk;
            nivelCrit = t.NivelCritico;
            ventOn = t.Ventilador;
            bombaOn = t.Bomba;
            uvOn = t.Uv;

            cTemp.SetValue(t.TemperaturaC);
            cHum.Invalid = !t.DhtOk;
            if (t.DhtOk) cHum.SetValue(t.Humedad);
            cLux.SetValue(t.Luz);
            cNivel.Critical = t.NivelCritico;

            tFan.SetOn(t.Ventilador);   tFan.Manual = t.VentManual;
            tRiego.SetOn(t.Bomba);      tRiego.Manual = t.BombaManual;
            tUv.SetOn(t.Uv);            tUv.Manual = t.UvManual;

            SetStatus("CONECTADO · " + link.NombrePuerto, Theme.Lime);
            ActualizarMascota();
        }

        void OnParametros(Parametros p)
        {
            ApplyToSliders(new[] { p.TempMax, p.HumMin, p.LuzMin, p.HoraOn, p.HoraOff, p.RiegoSeg });
        }

        // =====================================================
        // ACCIONES DEL USUARIO
        // =====================================================
        Parametros LeerParametros()
        {
            return new Parametros
            {
                TempMax = sTemp.Value, HumMin = sHum.Value, LuzMin = sLux.Value,
                HoraOn = sOn.Value, HoraOff = sOff.Value, RiegoSeg = sRiego.Value
            };
        }

        void GuardarPrograma()
        {
            if (link.EstaAbierto)
            {
                if (link.EnviarParametros(LeerParametros())) stage.ShowToast("Programa enviado al PIC");
                else stage.ShowToast("No se pudo enviar");
            }
            else
            {
                stage.ShowToast("Guardado (modo demo)");
            }
        }

        void TileClicked(ActuatorTile tile, string title, string id)
        {
            bool want = !tile.On;

            if (link.EstaAbierto)
            {
                if (id == "R" && want && nivelCrit)
                {
                    stage.ShowToast("Sin agua: la bomba está bloqueada");
                    return;
                }
                bool ok = id == "F" ? link.Ventilador(want) : id == "R" ? link.Riego(want) : link.Uv(want);
                if (!ok) { stage.ShowToast("No se pudo enviar la orden"); return; }
            }
            else if (id == "R" && want && nivelCrit)
            {
                stage.ShowToast("Sin agua: la bomba está bloqueada");
                return;
            }

            tile.SetOn(want);
            tile.Manual = true;
            if (id == "F") ventOn = want; else if (id == "R") bombaOn = want; else uvOn = want;
            stage.ShowToast(title + (want ? " encendido" : " apagado"));
            ActualizarMascota();
        }

        void VolverAutomatico()
        {
            if (link.EstaAbierto) link.Automatico("");
            tFan.Manual = false;
            tRiego.Manual = false;
            tUv.Manual = false;
            stage.ShowToast("Todo en automático");
        }

        void SelectPreset(int index, bool user)
        {
            for (int i = 0; i < presetCards.Count; i++) presetCards[i].Selected = (i == index);
            stage.Plant = presets[index].Plant;
            stage.ProfileName = presets[index].Name;

            int[] d = presets[index].Defaults;
            if (d != null) ApplyToSliders(d);

            if (user)
            {
                AppSettings.Set("Perfil", index.ToString());
                if (d != null && link.EstaAbierto)
                {
                    link.EnviarParametros(LeerParametrosDe(d));
                    stage.ShowToast("Perfil " + presets[index].Name + " aplicado");
                }
                else if (d != null) stage.ShowToast("Perfil " + presets[index].Name + " cargado");
                else stage.ShowToast("Perfil personalizado");
            }
        }

        static Parametros LeerParametrosDe(int[] d)
        {
            return new Parametros { TempMax = d[0], HumMin = d[1], LuzMin = d[2], HoraOn = d[3], HoraOff = d[4], RiegoSeg = d[5] };
        }

        void ApplyToSliders(int[] v)
        {
            sTemp.AnimateTo(v[0]);
            sHum.AnimateTo(v[1]);
            sLux.AnimateTo(v[2]);
            sOn.AnimateTo(v[3]);
            sOff.AnimateTo(v[4]);
            sRiego.AnimateTo(v[5]);
        }

        // =====================================================
        // MASCOTA: qué dice y cómo se siente
        // =====================================================
        void ActualizarMascota()
        {
            string msg;
            SnailMood mood = SnailMood.Feliz;

            if (link.EstaAbierto && !alive)
            {
                msg = "No escucho a la tarjeta. Revisa el cable o el Bluetooth.";
                mood = SnailMood.Preocupado;
            }
            else if (nivelCrit)
            {
                msg = "¡Tengo sed! Falta agua en el tanque, ¿me lo rellenas?";
                mood = SnailMood.Preocupado;
            }
            else if (link.EstaAbierto && !dhtOk)
            {
                msg = "No logro leer la humedad. Revisa el sensor DHT11.";
                mood = SnailMood.Preocupado;
            }
            else if (bombaOn)
            {
                msg = "Regando tus plantas… ¡glup, glup!";
                mood = SnailMood.Trabajando;
            }
            else if (ventOn)
            {
                msg = "Hace calor, ya encendí el ventilador.";
                mood = SnailMood.Trabajando;
            }
            else if (uvOn)
            {
                msg = "Dándoles un poquito de luz a las plantas.";
                mood = SnailMood.Trabajando;
            }
            else if (!link.EstaAbierto)
            {
                msg = "Estoy en modo demo. Conecta la tarjeta para empezar de verdad.";
            }
            else
            {
                msg = "Todo en orden. Tus plantas están felices.";
            }

            bg.Message = msg;
            bg.Mood = mood;
        }

        // =====================================================
        // MODO DEMO (solo sin conexión)
        // =====================================================
        void DemoToggleNivel()
        {
            if (link.EstaAbierto) return;
            nivelCrit = !nivelCrit;
            cNivel.Critical = nivelCrit;
            if (nivelCrit) { tRiego.SetOn(false); bombaOn = false; }
            ActualizarMascota();
        }

        void JitterValues()
        {
            temp += (rnd.NextDouble() - 0.5) * 0.6;
            hum += (rnd.NextDouble() - 0.5) * 3.0;
            lux += (rnd.NextDouble() - 0.5) * 8.0;
            temp = Math.Max(18, Math.Min(34, temp));
            hum = Math.Max(30, Math.Min(90, hum));
            lux = Math.Max(5, Math.Min(98, lux));
            cTemp.SetValue(temp); cHum.SetValue(hum); cLux.SetValue(lux);
        }

        void SimulateStep()
        {
            if (link.EstaAbierto) return;

            // Control automático de demostración (solo en los que no están en manual)
            if (!tFan.Manual) tFan.SetOn(temp >= sTemp.Value);
            if (!tRiego.Manual) tRiego.SetOn(hum < sHum.Value && !nivelCrit);
            if (!tUv.Manual) tUv.SetOn(lux < sLux.Value);
            if (nivelCrit) tRiego.SetOn(false);
            ventOn = tFan.On; bombaOn = tRiego.On; uvOn = tUv.On;

            temp += (rnd.NextDouble() - 0.5) * 0.6 - (tFan.On ? 0.3 : 0.0);
            hum += (rnd.NextDouble() - 0.5) * 3.0 + (tRiego.On ? 2.0 : -0.1);
            lux += (rnd.NextDouble() - 0.5) * 8.0 + (tUv.On ? 5.0 : 0.0);
            temp = Math.Max(18, Math.Min(34, temp));
            hum = Math.Max(30, Math.Min(90, hum));
            lux = Math.Max(5, Math.Min(98, lux));
            cTemp.SetValue(temp); cHum.SetValue(hum); cLux.SetValue(lux);

            ActualizarMascota();
        }
    }
}
