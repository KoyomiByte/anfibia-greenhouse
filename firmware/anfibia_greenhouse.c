/*
 * ============================================================================
 *  ANFIBIA greenhouse  -  Firmware PIC16F887 (CCS C)  -  Proyecto de invernadero automatico
 * ============================================================================
 *
 *  Control de ventilacion, riego e iluminacion con dos DHT11, un LDR y un
 *  flotador de nivel. Incluye LCD 16x2, UART, modo manual, parametros editables
 *  (guardados en EEPROM), reloj, horario de luz y proteccion de la bomba.
 *
 *  PINES
 *    LCD 16x2 .......... RW=RB0  RS=RB2  E=RB3  D4..D7=RB4..RB7
 *    DHT11 humedad ..... RC0
 *    DHT11 temperatura . RC1
 *    LDR ............... RA1 / AN1
 *    Boton de nivel .... RD0  (en ALTO = nivel critico; con resistencia a GND)
 *    LED alerta nivel .. RD1
 *    LED ventilador .... RD2
 *    LED bomba ......... RD3
 *    LED lampara UV .... RD4
 *    UART .............. TX = RC6, RX = RC7  (9600 8N1; HC-05 o USB-Serial)
 *                        Cruzado: TX del PIC -> RX del modulo, RX del PIC -> TX del modulo
 *
 *  PROTOCOLO (texto ASCII, una orden por linea terminada en \n)
 *   PC -> PIC:  F1/F0  R1/R0  U1/U0 (manual)   A / AF / AR / AU (volver a automatico)
 *               P,tmax,hmin,lmin,hon,hoff,rdur   T,hh,mm,ss   S   G   ?
 *   PIC -> PC:  D,temp10,hum,luz,nivel,vent,bomba,uv,manual,dhtok   P,...
 *               OK   ERR,CMD|PARAM|NIVEL   EV,NIVEL_CRITICO|NIVEL_OK   READY,INVERNADERO
 * ============================================================================
 */

#include <16F887.h>
#device ADC=10

#fuses INTRC_IO, NOWDT, NOPROTECT, NOLVP, MCLR, NOBROWNOUT, PUT
#use delay(INTERNAL=4000000)

#include <string.h>
#include <stdlib.h>
#include <ctype.h>

// ============================================================================
//  CONFIGURACION AJUSTABLE
// ============================================================================
#define LDR_INVERTIDO        0       // 1 si mas luz = menos voltaje en RA1
#define HIST_TEMP            1       // histeresis del ventilador (grados C)
#define HIST_LUZ             10      // histeresis de la lampara UV (%)
#define ESPERA_RIEGO_S       300     // espera minima entre riegos automaticos (s)
#define BOMBA_MANUAL_MAX_S   180     // tope de seguridad de la bomba en manual (s)
#define PERIODO_MUESTREO_S   2       // cada cuantos segundos se leen sensores y se reporta
#define FALLOS_MAX           3       // lecturas fallidas seguidas para marcar un DHT11 invalido

// Valores por omision (primer arranque; la interfaz los cambia con el comando P)
#define DEF_TMAX             30
#define DEF_HMIN             50
#define DEF_LMIN             30
#define DEF_HON              6
#define DEF_HOFF             20
#define DEF_RDUR             30

// ============================================================================
//  PINES
// ============================================================================
#define LCD_RS_PIN      PIN_B2
#define LCD_RW_PIN      PIN_B0
#define LCD_ENABLE_PIN  PIN_B3
#define LCD_DATA4       PIN_B4
#define LCD_DATA5       PIN_B5
#define LCD_DATA6       PIN_B6
#define LCD_DATA7       PIN_B7
#include <lcd.c>

#define DHT_HUMEDAD     PIN_C0
#define DHT_TEMP        PIN_C1

#define BOTON_AGUA      PIN_D0
#define LED_ALERTA      PIN_D1
#define LED_VENTILADOR  PIN_D2
#define LED_BOMBA       PIN_D3
#define LED_LAMPARA     PIN_D4

#use rs232(UART1, baud=9600, stream=SERIE, ERRORS)

// ============================================================================
//  VARIABLES GLOBALES
// ============================================================================
// Parametros de cuidado (EEPROM)
int8  p_tmax, p_hmin, p_lmin, p_hon, p_hoff, p_rdur;

// Mediciones
int16 temp10 = 0;              // temperatura en decimas de C (245 = 24.5 C)
int8  temperatura = 0;         // grados enteros
int8  humedad = 0;             // %
int8  luz = 0;                 // %
int1  humedad_ok = 0, temperatura_ok = 0;
int8  fallos_hum = 0, fallos_temp = 0;
int8  datos[5];                // trama cruda del DHT11

// Nivel de agua
int8  nivel_crit = 0, nivel_raw = 0, nivel_cnt = 0;

// Salidas y modos
int8  vent = 0, bomba = 0, uv = 0;
int8  man_vent = 0, man_bomba = 0, man_uv = 0;
int16 riego_t = 0;             // segundos restantes de riego
int16 espera = 0;              // segundos restantes de espera entre riegos

// Reloj interno (lo pone la PC con el comando T)
int8  hh = 0, mm = 0, ss = 0, decimas = 0, reloj_valido = 0;
int1  flag_100ms = 0, flag_seg = 0;
int8  cont_muestreo = 0;

// Recepcion serie
#define RX_SIZE    32
#define LINEA_MAX  40
int8  rx_buf[RX_SIZE];
int8  rx_head = 0, rx_tail = 0;
char  linea[LINEA_MAX];
int8  linea_i = 0;

#define EE_MAGIC   0xA5

// ============================================================================
//  INTERRUPCIONES
// ============================================================================
#int_rda
void rda_isr(void)
{
   int8 c = fgetc(SERIE);
   int8 next = (rx_head + 1) & (RX_SIZE - 1);
   if(next != rx_tail)
   {
      rx_buf[rx_head] = c;
      rx_head = next;
   }
}

// Base de tiempo: Timer1 desborda cada 100 ms
//   4 MHz / 4 = 1 MHz; /8 = 125 kHz; 12500 cuentas = 100 ms
#int_timer1
void tick_isr(void)
{
   set_timer1(65536 - 12500);
   flag_100ms = 1;

   if(++decimas >= 10)
   {
      decimas = 0;
      flag_seg = 1;
      if(++ss >= 60)
      {
         ss = 0;
         if(++mm >= 60)
         {
            mm = 0;
            if(++hh >= 24) hh = 0;
         }
      }
   }
}

// ============================================================================
//  UTILIDADES
// ============================================================================
int8 limitar(int8 v, int8 mn, int8 mx)
{
   if(v < mn) return mn;
   if(v > mx) return mx;
   return v;
}

void validar_parametros(void)
{
   p_tmax = limitar(p_tmax, 10, 45);
   p_hmin = limitar(p_hmin, 10, 95);
   p_lmin = limitar(p_lmin, 0, 100);
   p_hon  = limitar(p_hon, 0, 23);
   p_hoff = limitar(p_hoff, 0, 23);
   p_rdur = limitar(p_rdur, 5, 120);
}

void guardar_parametros(void)
{
   write_eeprom(0, EE_MAGIC);
   write_eeprom(1, p_tmax);
   write_eeprom(2, p_hmin);
   write_eeprom(3, p_lmin);
   write_eeprom(4, p_hon);
   write_eeprom(5, p_hoff);
   write_eeprom(6, p_rdur);
}

void cargar_parametros(void)
{
   if(read_eeprom(0) == EE_MAGIC)
   {
      p_tmax = read_eeprom(1);
      p_hmin = read_eeprom(2);
      p_lmin = read_eeprom(3);
      p_hon  = read_eeprom(4);
      p_hoff = read_eeprom(5);
      p_rdur = read_eeprom(6);
   }
   else
   {
      p_tmax = DEF_TMAX;
      p_hmin = DEF_HMIN;
      p_lmin = DEF_LMIN;
      p_hon  = DEF_HON;
      p_hoff = DEF_HOFF;
      p_rdur = DEF_RDUR;
   }
   validar_parametros();
   guardar_parametros();
}

// TRUE si la hora actual esta dentro de la ventana de luz programada.
// Si el reloj aun no se ha puesto, o hon == hoff, la ventana se considera abierta.
int1 en_horario(void)
{
   if(!reloj_valido || p_hon == p_hoff) return TRUE;
   if(p_hon < p_hoff) return (hh >= p_hon && hh < p_hoff);
   return (hh >= p_hon || hh < p_hoff);
}

// ============================================================================
//  SENSORES
// ============================================================================
// Espera a que DHT_HUMEDAD tome el nivel pedido (Timer0 = 1 us por cuenta a 4 MHz)
int1 esperar_hum(int1 nivel)
{
   set_timer0(0);
   while(input(DHT_HUMEDAD) != nivel)
   {
      if(get_timer0() > 120) return 0;
   }
   return 1;
}

// Lee la trama completa del DHT11 en DHT_HUMEDAD. TRUE si el checksum es correcto.
int1 trama_humedad(void)
{
   int8 i, j, dur;
   int1 ok = TRUE;

   // Senal de inicio: 20 ms en bajo y liberar la linea
   output_drive(DHT_HUMEDAD);
   output_low(DHT_HUMEDAD);
   delay_ms(20);
   output_float(DHT_HUMEDAD);
   delay_us(30);

   // Zona critica de tiempo: sin interrupciones
   disable_interrupts(GLOBAL);

   if(!esperar_hum(0))      ok = FALSE;
   else if(!esperar_hum(1)) ok = FALSE;
   else if(!esperar_hum(0)) ok = FALSE;

   for(i = 0; i < 5 && ok; i++)
   {
      datos[i] = 0;
      for(j = 0; j < 8; j++)
      {
         if(!esperar_hum(1)) { ok = FALSE; break; }

         set_timer0(0);
         while(input(DHT_HUMEDAD))
         {
            if(get_timer0() > 120) { ok = FALSE; break; }
         }
         if(!ok) break;
         dur = get_timer0();

         datos[i] <<= 1;
         if(dur > 40) datos[i] |= 1;
      }
   }

   enable_interrupts(GLOBAL);

   if(!ok) return FALSE;
   return ((int8)(datos[0] + datos[1] + datos[2] + datos[3]) == datos[4]);
}

// Espera a que DHT_TEMP tome el nivel pedido (Timer0 = 1 us por cuenta a 4 MHz)
int1 esperar_tmp(int1 nivel)
{
   set_timer0(0);
   while(input(DHT_TEMP) != nivel)
   {
      if(get_timer0() > 120) return 0;
   }
   return 1;
}

// Lee la trama completa del DHT11 en DHT_TEMP. TRUE si el checksum es correcto.
int1 trama_temp(void)
{
   int8 i, j, dur;
   int1 ok = TRUE;

   // Senal de inicio: 20 ms en bajo y liberar la linea
   output_drive(DHT_TEMP);
   output_low(DHT_TEMP);
   delay_ms(20);
   output_float(DHT_TEMP);
   delay_us(30);

   // Zona critica de tiempo: sin interrupciones
   disable_interrupts(GLOBAL);

   if(!esperar_tmp(0))      ok = FALSE;
   else if(!esperar_tmp(1)) ok = FALSE;
   else if(!esperar_tmp(0)) ok = FALSE;

   for(i = 0; i < 5 && ok; i++)
   {
      datos[i] = 0;
      for(j = 0; j < 8; j++)
      {
         if(!esperar_tmp(1)) { ok = FALSE; break; }

         set_timer0(0);
         while(input(DHT_TEMP))
         {
            if(get_timer0() > 120) { ok = FALSE; break; }
         }
         if(!ok) break;
         dur = get_timer0();

         datos[i] <<= 1;
         if(dur > 40) datos[i] |= 1;
      }
   }

   enable_interrupts(GLOBAL);

   if(!ok) return FALSE;
   return ((int8)(datos[0] + datos[1] + datos[2] + datos[3]) == datos[4]);
}

void leer_humedad(void)
{
   if(trama_humedad())
   {
      humedad = datos[0];
      humedad_ok = 1;
      fallos_hum = 0;
   }
   else
   {
      if(fallos_hum < 255) fallos_hum++;
      if(fallos_hum >= FALLOS_MAX) humedad_ok = 0;
   }
}

void leer_temperatura(void)
{
   if(trama_temp())
   {
      temperatura = datos[2];
      temp10 = (int16)datos[2] * 10 + (datos[3] % 10);
      temperatura_ok = 1;
      fallos_temp = 0;
   }
   else
   {
      if(fallos_temp < 255) fallos_temp++;
      if(fallos_temp >= FALLOS_MAX) temperatura_ok = 0;
   }
}

void leer_luz(void)
{
   int16 acum = 0;
   int8 k;

   set_adc_channel(1);
   delay_us(30);
   for(k = 0; k < 8; k++)
   {
      acum += read_adc();
      delay_ms(5);
   }
   acum = acum / 8;

   luz = (int8)(((int32)acum * 100) / 1023);
#if LDR_INVERTIDO
   luz = 100 - luz;
#endif
}

// ============================================================================
//  SALIDAS Y PANTALLA
// ============================================================================
void aplicar_salidas(void)
{
   output_bit(LED_VENTILADOR, vent);
   output_bit(LED_BOMBA, bomba);
   output_bit(LED_LAMPARA, uv);
   output_bit(LED_ALERTA, nivel_crit);
}

void actualizar_lcd(void)
{
   lcd_gotoxy(1, 1);
   if(humedad_ok) printf(lcd_putc, "H:%2u%% ", humedad);
   else           printf(lcd_putc, "H:-- ");

   if(temperatura_ok) printf(lcd_putc, "T:%2uC      ", temperatura);
   else               printf(lcd_putc, "T:--       ");

   lcd_gotoxy(1, 2);
   printf(lcd_putc, "Luz:%3u%% F%uB%uU%u%c", luz, vent, bomba, uv, nivel_crit ? '!' : ' ');
}

// ============================================================================
//  ENVIO A LA PC
// ============================================================================
void enviar_datos(void)
{
   int8 man = man_vent | (man_bomba << 1) | (man_uv << 2);
   fprintf(SERIE, "D,%lu,%u,%u,%u,%u,%u,%u,%u,%u\r\n",
           temp10, humedad, luz, nivel_crit, vent, bomba, uv, man, humedad_ok);
}

void enviar_parametros(void)
{
   fprintf(SERIE, "P,%u,%u,%u,%u,%u,%u\r\n", p_tmax, p_hmin, p_lmin, p_hon, p_hoff, p_rdur);
}

// ============================================================================
//  CONTROL AUTOMATICO
// ============================================================================
void control(void)
{
   // ---- Ventilador: enciende al llegar a tmax, apaga HIST_TEMP grados por debajo ----
   if(!man_vent)
   {
      if(!temperatura_ok)
         vent = 0;
      else if(temperatura >= p_tmax)
         vent = 1;
      else if(temperatura + HIST_TEMP <= p_tmax)
         vent = 0;
   }

   // ---- Bomba: nunca funciona con nivel critico (proteccion contra marcha en seco) ----
   if(nivel_crit)
   {
      bomba = 0;
      riego_t = 0;
   }
   else if(!man_bomba)
   {
      if(!bomba && humedad_ok && humedad < p_hmin && espera == 0)
      {
         bomba = 1;
         riego_t = p_rdur;
      }
   }

   // ---- Lampara UV: solo dentro del horario y cuando hay poca luz ----
   if(!man_uv)
   {
      if(en_horario())
      {
         if(luz < p_lmin)
            uv = 1;
         else if(luz >= p_lmin + HIST_LUZ)
            uv = 0;
      }
      else
      {
         uv = 0;
      }
   }
}

// ============================================================================
//  ORDENES DESDE LA PC
// ============================================================================
// Lee los numeros separados por comas que siguen a la letra de la orden.
// "P,30,50,30,6,20,30" -> v = {30,50,30,6,20,30}. Devuelve cuantos leyo.
int8 leer_campos(char *s, int8 *v, int8 maximo)
{
   int8 n = 0;
   int16 acc;
   int1 hay;

   while(*s != 0 && *s != ',') s++;      // salta la letra de la orden

   while(*s == ',' && n < maximo)
   {
      s++;
      acc = 0;
      hay = 0;
      while(*s >= '0' && *s <= '9')
      {
         acc = acc * 10 + (*s - '0');
         if(acc > 255) acc = 255;
         hay = 1;
         s++;
      }
      if(!hay) break;                    // campo vacio
      v[n++] = (int8)acc;
   }
   return n;
}

void ejecutar(char *s)
{
   char c = toupper(s[0]);
   char k = toupper(s[1]);

   // ---------- Manual: F1 F0 R1 R0 U1 U0 ----------
   if(c == 'F' || c == 'R' || c == 'U')
   {
      if(k != '0' && k != '1')
      {
         fprintf(SERIE, "ERR,CMD\r\n");
         return;
      }
      if(c == 'F')
      {
         man_vent = 1;
         vent = (k == '1');
      }
      else if(c == 'U')
      {
         man_uv = 1;
         uv = (k == '1');
      }
      else
      {
         if(k == '1' && nivel_crit)
         {
            fprintf(SERIE, "ERR,NIVEL\r\n");
            return;
         }
         man_bomba = 1;
         bomba = (k == '1');
         riego_t = bomba ? BOMBA_MANUAL_MAX_S : 0;
      }
   }
   // ---------- Volver a automatico: A, AF, AR, AU ----------
   else if(c == 'A')
   {
      if(k == 0)        { man_vent = 0; man_bomba = 0; man_uv = 0; }
      else if(k == 'F') man_vent = 0;
      else if(k == 'R') man_bomba = 0;
      else if(k == 'U') man_uv = 0;
      else
      {
         fprintf(SERIE, "ERR,CMD\r\n");
         return;
      }
   }
   // ---------- Programar parametros ----------
   else if(c == 'P')
   {
      int8 v[6];
      int8 n = leer_campos(s, v, 6);

      if(n < 6)
      {
         fprintf(SERIE, "ERR,PARAM\r\n");
         return;
      }
      p_tmax = v[0];
      p_hmin = v[1];
      p_lmin = v[2];
      p_hon  = v[3];
      p_hoff = v[4];
      p_rdur = v[5];
      validar_parametros();
      guardar_parametros();
      enviar_parametros();
   }
   // ---------- Reloj ----------
   else if(c == 'T')
   {
      int8 v[3];
      int8 n = leer_campos(s, v, 3);

      if(n < 3 || v[0] > 23 || v[1] > 59 || v[2] > 59)
      {
         fprintf(SERIE, "ERR,PARAM\r\n");
         return;
      }
      disable_interrupts(GLOBAL);
      hh = v[0];
      mm = v[1];
      ss = v[2];
      decimas = 0;
      enable_interrupts(GLOBAL);
      reloj_valido = 1;
   }
   // ---------- Consultas ----------
   else if(c == 'S')
   {
      enviar_datos();
      return;
   }
   else if(c == 'G')
   {
      enviar_parametros();
      return;
   }
   else if(c == '?')
   {
      fprintf(SERIE, "ID,INVERNADERO,1.0\r\n");
      return;
   }
   else
   {
      fprintf(SERIE, "ERR,CMD\r\n");
      return;
   }

   // Orden aceptada: aplicar de inmediato y confirmar
   control();
   aplicar_salidas();
   actualizar_lcd();
   fprintf(SERIE, "OK\r\n");
   enviar_datos();
}

// Arma lineas con los caracteres que llegan por la UART
void procesar_serial(void)
{
   int8 c;

   while(rx_tail != rx_head)
   {
      c = rx_buf[rx_tail];
      rx_tail = (rx_tail + 1) & (RX_SIZE - 1);

      if(c == '\n' || c == '\r')
      {
         if(linea_i > 0)
         {
            linea[linea_i] = 0;
            linea_i = 0;
            ejecutar(linea);
         }
      }
      else if(linea_i < LINEA_MAX - 1)
      {
         linea[linea_i++] = c;
      }
      else
      {
         linea_i = 0;   // linea demasiado larga: se descarta
      }
   }
}

// ============================================================================
//  TAREAS PERIODICAS
// ============================================================================
void tarea_100ms(void)
{
   int8 raw = input(BOTON_AGUA);      // en ALTO = nivel critico

   // Boton con antirrebote de 300 ms
   if(raw == nivel_raw)
   {
      if(nivel_cnt < 255) nivel_cnt++;
   }
   else
   {
      nivel_raw = raw;
      nivel_cnt = 0;
   }

   if(nivel_cnt >= 3 && nivel_crit != nivel_raw)
   {
      nivel_crit = nivel_raw;
      if(nivel_crit)
         fprintf(SERIE, "EV,NIVEL_CRITICO\r\n");
      else
         fprintf(SERIE, "EV,NIVEL_OK\r\n");
      control();
      aplicar_salidas();
      actualizar_lcd();
      enviar_datos();
   }
}

void tarea_1s(void)
{
   if(espera > 0) espera--;

   // Fin del riego (automatico o tope de seguridad en manual)
   if(bomba && riego_t > 0)
   {
      riego_t--;
      if(riego_t == 0)
      {
         bomba = 0;
         if(!man_bomba) espera = ESPERA_RIEGO_S;
         aplicar_salidas();
         enviar_datos();
      }
   }

   // Lectura de sensores, control y reporte
   if(++cont_muestreo >= PERIODO_MUESTREO_S)
   {
      cont_muestreo = 0;

      leer_humedad();
      leer_temperatura();
      leer_luz();

      control();
      aplicar_salidas();
      actualizar_lcd();
      enviar_datos();
   }
}

// ============================================================================
//  PROGRAMA PRINCIPAL
// ============================================================================
void main(void)
{
   setup_oscillator(OSC_4MHZ);

   // ADC para el LDR en RA1
   setup_adc_ports(sAN1 | VSS_VDD);
   setup_adc(ADC_CLOCK_DIV_8);
   setup_comparator(NC_NC_NC_NC);

   // Timer0 para medir los pulsos del DHT11 (1 us por cuenta)
   setup_timer_0(RTCC_INTERNAL | RTCC_DIV_1);

   // RD0 entrada (boton); RD1-RD7 salidas
   set_tris_d(0b00000001);

   output_low(LED_ALERTA);
   output_low(LED_VENTILADOR);
   output_low(LED_BOMBA);
   output_low(LED_LAMPARA);
   output_float(DHT_HUMEDAD);
   output_float(DHT_TEMP);

   cargar_parametros();

   lcd_init();
   lcd_putc('\f');
   lcd_gotoxy(1, 1);
   printf(lcd_putc, "ANFIBIA         ");
   lcd_gotoxy(1, 2);
   printf(lcd_putc, "greenhouse v1.0 ");

   // Nivel inicial sin generar evento
   nivel_raw = input(BOTON_AGUA);
   nivel_crit = nivel_raw;

   // Base de tiempo y UART por interrupcion
   setup_timer_1(T1_INTERNAL | T1_DIV_BY_8);
   set_timer1(65536 - 12500);
   enable_interrupts(INT_TIMER1);
   enable_interrupts(INT_RDA);
   enable_interrupts(GLOBAL);

   delay_ms(1500);                // los DHT11 necesitan ~1 s tras energizar

   fprintf(SERIE, "READY,INVERNADERO\r\n");
   enviar_parametros();

   // Primera lectura
   leer_humedad();
   leer_temperatura();
   leer_luz();
   control();
   aplicar_salidas();
   actualizar_lcd();
   enviar_datos();

   while(TRUE)
   {
      procesar_serial();

      if(flag_100ms)
      {
         flag_100ms = 0;
         tarea_100ms();
      }

      if(flag_seg)
      {
         flag_seg = 0;
         tarea_1s();
      }
   }
}
