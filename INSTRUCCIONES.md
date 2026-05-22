# HuevControl

Aplicacion WPF para leer datos de un Arduino por puerto serial, validar el mensaje, reenviarlo por sockets TCP y mostrarlo en una interfaz grafica en tiempo real.

## Formato serial esperado

```text
PESO:XX.X;CATEGORIA:XXX;COLOR:XXX
```

Ejemplo:

```text
PESO:62.4;CATEGORIA:A;COLOR:Blanco
```

Cada mensaje debe terminar con salto de linea (`\n` o `\r\n`) para que el lector serial pueda procesarlo.

## Uso rapido

1. Abrir la solucion `HuevControl.sln` en Visual Studio.
2. Ejecutar el proyecto `HuevControl`.
3. Seleccionar el puerto serial del Arduino y la velocidad, por defecto `9600`.
4. Presionar `Iniciar servidor`.
5. Presionar `Conectar cliente`.
6. Presionar `Abrir serial`.

Cuando el Arduino envie un mensaje valido, el servidor lo transmite por TCP y el cliente actualiza los apartados de peso, categoria y color. El boton `Enviar prueba` sirve para validar la interfaz y el socket sin conectar el Arduino.

## Componentes principales

- `Models/EggMeasurement.cs`: modelo de lectura procesada.
- `Services/EggMessageParser.cs`: validacion e integridad del mensaje.
- `Services/SerialCommunication.cs`: lectura del puerto serial.
- `Services/SocketServer.cs`: servidor TCP y broadcast a clientes.
- `Services/SocketClient.cs`: cliente TCP para la interfaz grafica.
- `MainWindow.xaml` y `MainWindow.xaml.cs`: tablero visual y control de conexion.
