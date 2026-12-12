# ANFIBIA greenhouse

Invernadero automático: un PIC16F887 mide temperatura, humedad, luz y nivel de agua, y una aplicación de escritorio en C# permite monitorear y controlar el sistema en tiempo real.

Proyecto final de Microcontroladores y Microprocesadores, Ingeniería en Computación, FES Aragón (UNAM).

![Interfaz con el perfil de jitomate](docs/Anf_JiotomateDemo.png)
![Interfaz con el perfil de orquídea](docs/Anf_OrquídeaDemo.png)
![Interfaz desconectada](docs/Anf_Desconectado.png)
![Interfaz con el perfil manual](docs/Anf_ManualDesconectado.png)


## Funciones

- Lectura en vivo de temperatura, humedad, luz y nivel de agua
- Control automático de ventilación, riego e iluminación
- Control manual de cada actuador desde la interfaz
- Perfiles de cuidado (jitomate, orquídea y personalizado)
- Parámetros guardados en la EEPROM del PIC
- Protección de la bomba cuando el nivel de agua es crítico
- Modo demo para probar la interfaz sin hardware

## Arquitectura

```mermaid
flowchart LR
    S[DHT11 x2 · LDR · flotador] --> P[PIC16F887]
    P --> A[Ventilador · bomba · lámpara UV · alerta]
    P --> L[LCD 16x2]
    P <-->|UART 9600 8N1 · HC-05 o USB-Serial| I[Aplicación C# WinForms]
```

## Tecnologías

- **Firmware:** C (compilador CCS), PIC16F887 a 4 MHz
- **Aplicación:** C#, .NET 8, Windows Forms, gráficos propios con GDI+
- **Comunicación:** puerto serie con un protocolo de texto propio

## Cómo ejecutarlo

**Aplicación** (Windows, SDK de .NET 8):

```
dotnet run --project Invernadero.csproj
```

**Firmware:** compila `firmware/anfibia_greenhouse.c` con CCS C y graba el `.hex` en el PIC. Los pines y el protocolo completo están documentados al inicio del archivo.

## Equipo

Proyecto desarrollado entre dos personas:

- **[Perez Ortiz Hugo]**: circuito físico y actuadores
- **[Vilchis Ibarra Omar]**: interfaz y firmware
