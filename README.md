# Aplicacion 3 (Windows Forms) - Simulador de impresion en red

Servidor de impresion por ticks: spooler, cola de espera y bandeja de salida.

## Estructuras (memoria estatica, sin colecciones nativas)
| Estructura | Archivo | Punteros | Uso en la app |
|---|---|---|---|
| Cola circular | Estructuras/ColaCircular.cs | front, rear, cantidad | Spooler de la impresora (5) |
| Cola simple | Estructuras/ColaSimple.cs | front, rear | Cola de espera del servidor (8) |
| Pila | Estructuras/Pila.cs | top | Bandeja de salida de hojas (15, LIFO) |

Metodos de la Pila: `Push`, `Pop`, `Peek`, `IsEmpty`, `IsFull`. Colas: `Enqueue`, `Dequeue`, `Peek`, `IsEmpty`, `IsFull`.

## Estructura del proyecto
- `Estructuras/` Pila, ColaSimple, ColaCircular (genericas sobre `T[]` de tamano fijo)
- `Dominio/` logica de negocio
- `UI/` formularios Windows Forms (FormPrincipal, Controles)
- `Program.cs` punto de entrada

## Ejecutar
Abrir `SimuladorImpresion.sln` en Visual Studio 2019/2022 (.NET Framework 4.8, C# 7.3) y presionar F5 (aplicacion Windows Forms).
Opcional: `SimuladorImpresion.exe 42` usa semilla fija para repetir la simulacion.
