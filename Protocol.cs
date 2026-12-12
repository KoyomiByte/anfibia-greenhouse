using System.Globalization;

namespace Invernadero
{
    // Lectura de sensores y estado de salidas que manda el PIC (línea "D,...")
    internal class Telemetria
    {
        public double TemperaturaC;
        public int Humedad;          // % (DHT11)
        public int Luz;              // 0-100 % (LDR)
        public bool NivelCritico;    // flotador activado
        public bool Ventilador, Bomba, Uv;
        public bool VentManual, BombaManual, UvManual;
        public bool DhtOk;
    }

    // Parámetros de cuidado (línea "P,...")
    internal class Parametros
    {
        public int TempMax;   // 10-45 °C
        public int HumMin;    // 10-95 %
        public int LuzMin;    // 0-100 %
        public int HoraOn;    // 0-23
        public int HoraOff;   // 0-23
        public int RiegoSeg;  // 5-120 s
    }

    internal static class Protocolo
    {
        static bool Entero(string s, out int v)
        {
            return int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
        }

        // D,temp10,hum,luz,nivel,vent,bomba,uv,manual,dhtok
        public static bool TryParseDatos(string linea, out Telemetria t)
        {
            t = null;
            string[] p = linea.Split(',');
            if (p.Length < 10 || p[0] != "D") return false;

            int temp10, hum, luz, nivel, vent, bomba, uv, man, dht;
            if (!Entero(p[1], out temp10) || !Entero(p[2], out hum) || !Entero(p[3], out luz) ||
                !Entero(p[4], out nivel) || !Entero(p[5], out vent) || !Entero(p[6], out bomba) ||
                !Entero(p[7], out uv) || !Entero(p[8], out man) || !Entero(p[9], out dht))
                return false;

            t = new Telemetria
            {
                TemperaturaC = temp10 / 10.0,
                Humedad = hum,
                Luz = luz,
                NivelCritico = nivel != 0,
                Ventilador = vent != 0,
                Bomba = bomba != 0,
                Uv = uv != 0,
                VentManual = (man & 1) != 0,
                BombaManual = (man & 2) != 0,
                UvManual = (man & 4) != 0,
                DhtOk = dht != 0
            };
            return true;
        }

        // P,tmax,hmin,lmin,hon,hoff,rdur
        public static bool TryParseParametros(string linea, out Parametros q)
        {
            q = null;
            string[] p = linea.Split(',');
            if (p.Length < 7 || p[0] != "P") return false;

            int a, b, c, d, e, f;
            if (!Entero(p[1], out a) || !Entero(p[2], out b) || !Entero(p[3], out c) ||
                !Entero(p[4], out d) || !Entero(p[5], out e) || !Entero(p[6], out f))
                return false;

            q = new Parametros { TempMax = a, HumMin = b, LuzMin = c, HoraOn = d, HoraOff = e, RiegoSeg = f };
            return true;
        }
    }
}
