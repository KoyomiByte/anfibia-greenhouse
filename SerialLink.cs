using System;
using System.IO.Ports;
using System.Text;
using System.Threading;

namespace Invernadero
{
    // Comunicación con el PIC por puerto serie (HC-05 o USB-Serial, 9600 8N1).
    // Todos los eventos se disparan en el hilo de la interfaz.
    internal class SerialLink : IDisposable
    {
        SerialPort port;
        readonly SynchronizationContext ui;
        readonly StringBuilder rx = new StringBuilder();
        readonly object txLock = new object();

        public event Action<Telemetria> DatosRecibidos;
        public event Action<Parametros> ParametrosRecibidos;
        public event Action<bool> NivelCambio;          // true = nivel crítico
        public event Action<string> ErrorDelPic;        // "NIVEL", "CMD", "PARAM"
        public event Action Confirmado;                 // el PIC respondió OK
        public event Action<string> LineaRecibida;      // cualquier línea (útil para depurar)
        public event Action<string> ConexionPerdida;    // el puerto falló al escribir

        public SerialLink()
        {
            ui = SynchronizationContext.Current ?? new SynchronizationContext();
        }

        public bool EstaAbierto { get { return port != null && port.IsOpen; } }
        public string NombrePuerto { get { return port != null ? port.PortName : ""; } }

        // ------------------------------------------------------------
        public void Abrir(string nombre, int baudios)
        {
            Cerrar();
            var p = new SerialPort(nombre, baudios, Parity.None, 8, StopBits.One)
            {
                Encoding = Encoding.ASCII,
                ReadTimeout = 500,
                WriteTimeout = 500,
                NewLine = "\n"
            };
            p.DataReceived += Port_DataReceived;
            try
            {
                p.Open();
            }
            catch
            {
                p.DataReceived -= Port_DataReceived;
                p.Dispose();
                throw;
            }
            rx.Clear();
            port = p;
        }

        public void Cerrar()
        {
            var p = port;
            port = null;
            if (p == null) return;
            try
            {
                p.DataReceived -= Port_DataReceived;
                if (p.IsOpen) p.Close();
            }
            catch { }
            try { p.Dispose(); } catch { }
        }

        public void Dispose() { Cerrar(); }

        // ------------------------------------------------------------
        // Recepción (hilo secundario): arma líneas y las manda a la interfaz
        void Port_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                var p = (SerialPort)sender;
                string data = p.ReadExisting();
                if (data.Length == 0) return;

                rx.Append(data);
                string all = rx.ToString();
                int idx;
                while ((idx = all.IndexOf('\n')) >= 0)
                {
                    string line = all.Substring(0, idx).Trim('\r', ' ');
                    all = all.Substring(idx + 1);
                    if (line.Length > 0) ui.Post(_ => Despachar(line), null);
                }
                rx.Clear();
                if (all.Length < 200) rx.Append(all);
            }
            catch { /* el puerto se está cerrando */ }
        }

        void Despachar(string line)
        {
            if (LineaRecibida != null) LineaRecibida(line);

            Telemetria t;
            Parametros q;
            if (Protocolo.TryParseDatos(line, out t))
            {
                if (DatosRecibidos != null) DatosRecibidos(t);
            }
            else if (Protocolo.TryParseParametros(line, out q))
            {
                if (ParametrosRecibidos != null) ParametrosRecibidos(q);
            }
            else if (line == "EV,NIVEL_CRITICO")
            {
                if (NivelCambio != null) NivelCambio(true);
            }
            else if (line == "EV,NIVEL_OK")
            {
                if (NivelCambio != null) NivelCambio(false);
            }
            else if (line == "OK")
            {
                if (Confirmado != null) Confirmado();
            }
            else if (line.StartsWith("ERR,"))
            {
                if (ErrorDelPic != null) ErrorDelPic(line.Substring(4));
            }
        }

        // ------------------------------------------------------------
        // Envío
        public bool Enviar(string orden)
        {
            lock (txLock)
            {
                try
                {
                    if (port == null || !port.IsOpen) return false;
                    port.Write(orden + "\n");
                    return true;
                }
                catch (Exception ex)
                {
                    string msg = ex.Message;
                    ui.Post(_ =>
                    {
                        Cerrar();
                        if (ConexionPerdida != null) ConexionPerdida(msg);
                    }, null);
                    return false;
                }
            }
        }

        public bool Ventilador(bool encender) { return Enviar(encender ? "F1" : "F0"); }
        public bool Riego(bool encender)      { return Enviar(encender ? "R1" : "R0"); }
        public bool Uv(bool encender)         { return Enviar(encender ? "U1" : "U0"); }

        // "" = todos, "F" = ventilador, "R" = riego, "U" = UV
        public bool Automatico(string actuador) { return Enviar("A" + actuador); }

        public bool EnviarParametros(Parametros p)
        {
            return Enviar("P," + p.TempMax + "," + p.HumMin + "," + p.LuzMin + "," +
                          p.HoraOn + "," + p.HoraOff + "," + p.RiegoSeg);
        }

        public bool EnviarHora(DateTime t)
        {
            return Enviar("T," + t.Hour + "," + t.Minute + "," + t.Second);
        }

        public bool PedirDatos()      { return Enviar("S"); }
        public bool PedirParametros() { return Enviar("G"); }
    }
}
