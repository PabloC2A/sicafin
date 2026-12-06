# Catálogo de patrones de diseño

Resumen propio de https://refactoring.guru/design-patterns/catalog y de la página de cada patrón.

Índice: [Creacionales](#creacionales) · [Estructurales](#estructurales) · [De comportamiento](#de-comportamiento) · [Críticas](#críticas)

## Creacionales

Mecanismos de creación de objetos que aumentan la flexibilidad y la reutilización.

| Patrón | Intención | Usar cuando | Costo o riesgo |
|---|---|---|---|
| Factory Method | La superclase ofrece la creación y las subclases deciden el tipo | No se conocen de antemano los tipos concretos, o se quiere que terceros extiendan componentes | Muchas subclases nuevas; encaja mejor sobre una jerarquía existente |
| Abstract Factory | Crear familias de objetos relacionados sin nombrar clases concretas | Los productos deben ser compatibles entre sí y habrá familias nuevas | Muchas interfaces y clases |
| Builder | Construir un objeto complejo paso a paso | Hay constructores telescópicos o varias representaciones del mismo producto | Más clases |
| Prototype | Copiar objetos sin depender de su clase | No se conoce la clase concreta, o hay subclases que solo difieren en su configuración | Clonar referencias circulares es delicado |
| Singleton | Una sola instancia con acceso global | De verdad debe existir una única instancia compartida | Resuelve dos problemas a la vez, oculta mal diseño, exige cuidado con hilos y dificulta las pruebas |

## Estructurales

Cómo ensamblar objetos y clases en estructuras mayores sin perder flexibilidad ni eficiencia.

| Patrón | Intención | Usar cuando | Costo o riesgo |
|---|---|---|---|
| Adapter | Hacer colaborar interfaces incompatibles | Una clase útil no encaja con el resto del código | A veces es más simple cambiar la clase adaptada |
| Bridge | Separar abstracción e implementación en dos jerarquías | Una clase crece en dos o más dimensiones independientes | Complica una clase ya cohesiva |
| Composite | Tratar igual hojas y contenedores de un árbol | El modelo es parte-todo | Interfaz común forzada o demasiado general |
| Decorator | Añadir comportamiento envolviendo el objeto | Se combinan responsabilidades en ejecución o no se puede heredar (`sealed`) | Cuesta quitar una capa y el orden influye |
| Facade | Interfaz simple sobre un subsistema complejo | Los clientes usan una fracción del subsistema o se definen entradas por capa | Puede volverse un objeto dios |
| Flyweight | Compartir estado común para ahorrar memoria | Hay muchísimos objetos similares y la memoria no alcanza | Más CPU y mucha complejidad; solo con necesidad medida |
| Proxy | Sustituto que controla el acceso a otro objeto | Carga diferida, control de acceso, servicio remoto, registro o caché | Más clases y respuesta más lenta |

## De comportamiento

Algoritmos y reparto de responsabilidades entre objetos.

| Patrón | Intención | Usar cuando | Costo o riesgo |
|---|---|---|---|
| Chain of Responsibility | Pasar la petición por una cadena de manejadores | Importa el orden o el conjunto de manejadores cambia | Una petición puede quedar sin atender |
| Command | Convertir una petición en objeto | Hay que encolar, programar, enviar o deshacer operaciones | Una capa más entre emisor y receptor |
| Iterator | Recorrer una colección sin exponer su estructura | El recorrido es complejo o se repite | Excesivo con colecciones simples |
| Mediator | Los objetos se comunican solo a través de un mediador | El acoplamiento cruzado impide cambiar o reutilizar componentes | Puede volverse un objeto dios |
| Memento | Guardar y restaurar estado sin romper el encapsulado | Deshacer o revertir una operación | Consume memoria; hay que desechar copias viejas |
| Observer | Suscripción para notificar eventos | El conjunto de interesados es desconocido o cambia | El orden de notificación no está garantizado |
| State | La conducta cambia según el estado interno | Hay muchos estados y condicionales que cambian a menudo | Excesivo con pocos estados estables |
| Strategy | Familia de algoritmos intercambiables | Se cambia de algoritmo en ejecución o hay un condicional masivo | Con pocas variantes basta una lambda; el cliente debe conocerlas |
| Template Method | Esqueleto fijo con pasos redefinibles | Varias clases comparten casi el mismo algoritmo | Limita al cliente, puede romper LSP y empeora con muchos pasos |
| Visitor | Separar la operación de los objetos sobre los que actúa | Una operación recorre una estructura de clases distintas | Cada clase nueva obliga a cambiar todos los visitantes |

## Críticas

- Algunos patrones suplen carencias del lenguaje; una característica nativa puede bastar.
- Aplicarlos como dogma, sin adaptarlos, da soluciones ineficientes.
- El uso injustificado aparece cuando todo parece un clavo para el martillo recién aprendido.
