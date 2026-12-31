# PyroCrafter

Juego 3D en primera persona para PC: fabricar, probar y vender pirotecnia.
Unity 6000.7 LTS, URP 17 (Forward+), Input System, AI Navigation, ProBuilder, uGUI + TextMeshPro, DOTween.

## Reglas de diseño (no negociables)

- Un solo barrio continuo, sin pantallas de carga. Sin prestigio ni resets. No es un clicker.
- **Encendedor para todo:** cada producto se enciende con el encendedor (acción `Ignite`) sobre su mecha.
  No existe el raspado contra la cajita. El árbol de taller podrá mejorar el encendedor
  (largo, soplete, consola remota), pero nunca reemplazar la regla.
- El fosforito (pedito de vieja) es cartón enrollado + pólvora + mecha: chiquito y clásico.
- Toda receta nace `Untested`. Solo probarla en el patio la pasa a `ApprovedForSale`.
  La aprobación es por receta, no por unidad.
- Cliente esperando = campanita + "¡Hay gente en el puesto!".

## Armado paso a paso

- Se arma por pasos y medidas, nunca tirando piezas para que se junten solas:
  poner cartón → mantener para enrollar → N dosis → (separador → N dosis) → mantener para cerrar → (varilla guía) → poner la mecha.
- Sin manos ni rigs: los objetos se mueven solos, con animaciones cortas de DOTween sobre el visual,
  nunca sobre el Rigidbody.
- `AssemblyStation` tiene las reglas y un evento C# por paso; `AssemblyStationView` tiene lo visual.
- Los errores son reales y no se bloquean: cada cámara se puede dejar vacía o sobrecargar hasta `MaxPhysicalDoses`
  (`maxDoses + 2`). `MixValidity` (`Valid`, `Empty`, `Overloaded`) se deriva por cámara, y la falla ocurre al prenderlo.
- `FireworkRecipe` = carcasa + lista ordenada de `Chamber` + mecha. Es `Valid` solo si todas lo son; si no, manda la
  primera que falla (`FailedChamber`).
- `RecipeSignature`: `carcasa|cámara/cámara|mecha`, y `|varilla` al final solo si la carcasa lleva una. Dentro de una cámara no importa el orden de carga; el orden de las
  cámaras sí. Usa el `id` de cada asset: no cambiar un `id` ya publicado. Con 1 cámara es igual que antes de que existieran.
- El separador (`SeparatorSO`) lo define la carcasa, y cuántas cámaras entran, el árbol (`SkillTreeService.MaxChambersOf(carcasa)`).
- El libro de recetas es una guía, no un candado: nunca limita lo que se puede armar, no pausa ni frena al jugador.
- Por ahora: cartón chico (fosforito), cápsula plástica (bomba), tubo de vuelo (cañita) y cono (volcán); pólvora negra, 3 pigmentos,
  silbido, separador, varilla guía y mecha corta.

## Segunda línea: bombas y Banco 2

- Cada `AssemblyStation` trabaja con una sola carcasa (`casing`) y toma de ella los topes y los textos (`GameTextSO.StepsOf`).
  La Mesa 1 es del fosforito; el Banco 2, de la cápsula; el Banco 3, de la cañita; el Banco 4, del volcán.
  Una línea nueva es otra estación, no otra clase.
- `ShellSO.Kind` distingue el tubo, la cápsula, la cañita y el volcán. `ShellSO.Takes` dice qué insumos acepta; lo demás se rechaza
  con aviso. Los pigmentos van en todos menos en el fosforito (`TakesColor`).
- Un pigmento es un `ChemicalSO` con `isPigment`: ocupa lugar como una dosis, pero no explota. Una cámara solo con pigmentos es `Empty`.
- `ChemicalDose.MixColor` mezcla los pigmentos en proporción. Ese color sale en la punta, la explosión, las bandas y el montículo.
- `PyroEffect`: antes de cada cámara de una cápsula, la fase `TipLight` ilumina la punta. Con 3 cámaras también crepita.
- La punta es una lente (`FireworkItem.LightLens`) que se enciende con el color de la cámara que viene.

## Garage

- Está construido desde el inicio, con sus mesas. Nada aparece ni se mueve al desbloquear: solo se destraba o se destapa.
- `GarageDoor`: con candado hasta la habilidad `bombs`; después se abre y se cierra con `E`. No se guarda: arranca cerrada.
  Solo es sólida cerrada, y espera a que el jugador salga del marco. Al Logístico le abre sola y se cierra detrás de él.
- `WorkbenchUnlock` muestra el banco y saca la lona cuando se desbloquea su habilidad. Se deduce del árbol, no se guarda. En la escena
  el banco queda activo y se oculta en `Start`, porque Unity no agrupa en el static batching lo que está inactivo al cargar.
- Una partida vieja pudo dejar cosas donde ahora está el garage con candado (`IsShutIn`): al cargar vuelven a la mesa o a la puerta.

## Tercera línea: cañitas y Banco 3

- La versión no se elige, sale de la receta: con más de una carga es *de lluvia* (C); si no, con silbido es *silbadora* (B), y si no, *tranqui* (A).
  La de lluvia también silba si lleva el aditivo.
- La varilla guía (`GuideStickSO`) la define la carcasa. Es un paso propio (`AssemblyStep.Guided`), entre cerrar y la mecha.
- El silbido es un `ChemicalSO` con `isWhistle`: ocupa lugar, no explota ni da color, y alcanza con una dosis por cañita.
- No se enciende ni se lanza en la mano (`ShellSO.Flies`): va en el `LaunchStand` del patio o parada en el piso de `TestZone`.
  El soporte es solo un lugar donde apoyarla: quien decide si se puede prender es `FireworkItem`.
- `PyroEffect` maneja las fases (`Launch`, `Flight`) y `RocketFlight`, cómo sube y se ve. Altura (18, 21 y 27 m), duración y partículas de cada
  versión están ahí. El destello se queda más abajo (`AtMost`): desde el cielo no llegaría al patio. El sonido sí sale de donde está.
- Con una cámara mala, cualquiera sea, falla en el piso y nunca despega. Si despega, ya cuenta: siempre se abre sobre el patio.
- El bouquet de la de lluvia es opaco y fino a propósito, y se apaga en altura: transparente, pintaría medio cielo varias veces por frame.
- El Banco 3 está en el garage, contra la pared del fondo (habilidad `rockets`).
- Tamaño y piezas salen de `RocketShape.Size`: cualquier B es más grande que cualquier A, y cualquier C, que cualquier B; dentro de cada una, más dosis es más alta.
  Mide entre 0,32 y 0,49 m. Collar de bronce si silba, una banda por carga con su mezcla y una punta por versión.

## Cuarta línea: volcanes y Banco 4

- Dos versiones, según la receta: con algún pigmento es *de color*; si no, dorado. Una sola cámara: no lleva separador ni varilla.
- No se prende ni se lanza en la mano: se apoya parado en `TestZone` (`ShellSO.NeedsToStand`, igual que la cañita). Encendido, queda fijo.
- `PyroEffect` maneja la fase `Jet`; `FountainJet` es solo cómo se ve: la curva de potencia, la altura según la carga y las chispas.
  La luz pulsa con `Power`. En el pico (`PeakSeconds`) contagia a los de al lado, y paga y se aprueba al apagarse.
- `FountainShape` pone una capa gruesa por dosis: la pólvora abajo, en dorado, y los pigmentos encima. Mide de 0,12 m (1 dosis) a 0,25 m (5).
  El chorro sale de `FireworkItem.Mouth`, con el ancho de la boquilla.
- Vacío o sobrecargado falla como los demás, sin chorro.
- El Banco 4 está en el garage, junto al 3 (habilidad `fountains`, hija de `bombs`). Todo lo suyo se arma en `FountainBuilder`.

## Encendido y prueba

- `Ignite` solo prende un `FireworkItem` dentro de `TestZone` (el patio): apoyado, o en la mano si su carcasa es
  arrojable (`isThrowable`). Una cañita o un volcán, además, tienen que estar parados. Afuera, avisa con `NoticeRaised`.
  `IIgnitable.Ignite()` no sabe quién lo prende.
- `Lighter` anima el encendedor y recién prende cuando hay llama. Soltar o lanzar antes lo cancela.
- Cadena: `TestZone` → `PyroEffect` (del pool) → `FireworkTested` → `GameSession` aprueba y paga
  → `FireworkRewarded`, `RecipeApproved`, `WalletChanged` y `ProgressChanged` para la UI, o `NoticeRaised` si falló.
- Con varias cámaras explota de a una, y cada explosión que no es la última empuja el `Rigidbody`.
  La cadena se corta en la primera cámara mala, y también en la mano.
- Solo cuenta si todas las explosiones son `Valid` y ocurren en el patio, fuera de la mano (`BurstPlace`). Si no: $0, 0 XP y sin aprobar.
- Una primera cámara vacía quema la mecha entera antes de fallar, para no delatarse; una sobrecargada explota al 40 % de la mecha.
- Lo encendido pasa a la layer `Default`: `PlayerInteractor` solo toma como objetivo lo que está en `Interactable`.

## Reacción en cadena

- `TestZone.WentOff` sale con cada explosión válida en el patio y fuera de la mano. `ChainReaction` la escucha y prende lo que esté sin
  encender, quieto y apoyado a menos de `chainIgnitionRadius` (1,8 m), con un retardo de 0,15 a 0,35 s según la distancia.
- Los valores están en `Data/Config/ChainReactionConfig`. Con `maxBurning` ardiendo a la vez, los que siguen esperan su turno.
- Usa el mismo `CanIgnite` e `Ignite()` que el encendedor: cada uno valida, paga y falla por su cuenta. Uno malo no contagia a nadie.
- No hay loops: lo encendido ya no está en `Interactable`. Al cumplirse el retardo se vuelve a mirar, por si lo agarraron mientras tanto.
- La cañita que espera en el `LaunchStand` también se contagia: el soporte está en el patio.

## Progresión y árbol

- Una sola progresión: XP → nivel → puntos de habilidad. Los IP ya no existen. Todos los valores están en `Data/Config/ProgressionConfig`.
- XP base según cámaras y dosis, por `ShellSO.XpMultiplier`. La primera aprobación vale 5 veces la base **en total**; repetir vale 1, y vender, el 25 %.
- Cada detonación que cuenta paga el 50 % del precio de venta, también al repetir.
- `Wallet` usa `decimal` y guarda centavos enteros: nunca `float` ni enteros para plata. En pantalla, siempre `GameTextSO.FormatMoney`.
- Los nodos están en `Data/Skills` y su lista, con los padres antes que los hijos, en `Data/Config/SkillTree`. La vista se arma sola con eso.
- Un insumo que depende de una habilidad lo dice en `requiredSkill`: hasta entonces no se compra ni se usa.
- La UI no decide: pide con `SkillRequested` y escucha `SkillStatusChanged`.
- Atajos de desarrollo (`[DEV] +5 SP` y `[DEV] +$100` en el árbol): todo lo suyo va dentro de `#if UNITY_EDITOR || DEVELOPMENT_BUILD`,
  incluidos los textos, y usa los servicios reales con `DevGrantRequested`. `DevToolsTests` falla si algo queda afuera.

## Día y noche

- `DayNightConfigSO` tiene los horarios, los umbrales y el aspecto de cada fase. Todo se deriva de la hora:
  mover un umbral mueve con él la luz, el cielo y los Volumes.
- Valores aprobados: día de 12 minutos reales, arranque a las 10:00, "adelantar a la noche" a las 21:30
  y "dormir" a las 08:00.
- `GameClock` es la matemática; `DayNightCycleManager` avanza el reloj y aplica luz, cielo, Volumes y lámparas.
- La cama (`TimeSkipPoint`) salta a la próxima vez que sea esa hora: dormir pasada la medianoche no saltea un día.
- Para saber la hora o si es de día, escuchar `TimeChanged`: sale al empezar y cuando cambia el minuto o la fase.
- Una sola `Directional Light` hace de sol y de luna, y se turnan cuando casi no alumbra. Nunca llega a 0:
  URP la descartaría y cambiaría de variante de shader en pleno atardecer.
- El Bloom se ajusta en `Settings/DayVolume` y `Settings/NightVolume`; las lámparas, en sus prefabs.

## Puesto y clientes

- `StandController` tiene las reglas y es el único que vende: `TrySell` consulta `ProductRegistry` y paga `FireworkRecipe.SalePrice`
  (carcasa + varilla + `stageValue` por cada cámara extra + cada separador + cada dosis). Quién atiende lo decide su `IStandOperator`; un empleado se enchufa
  con `stand.Operator`, y `null` le devuelve el puesto al jugador.
- El aviso de rechazo es el mismo para sin probar, vacío y sobrecargado, para no delatar al vacío. Los estantes usan el mismo.
- Estantes: `StandShelf` guarda uno por lugar y solo acepta `ApprovedForSale`. Un lugar está ocupado mientras el fosforito sea su hijo,
  así que agarrarlo ya lo libera. `StandShelves` los muestra según `SkillTreeService.ShelfCount`.
- El cliente reserva al salir hacia el puesto (`StandController.Reserved`). Lo reservado no se mueve del estante hasta que se paga:
  irse solo borra la reserva. Con la mano libre, `E` en el mostrador lo cobra.
- `SellerAgent` aparece con la habilidad `seller` y enchufa `AutomatedStandOperator`, que solo cobra lo reservado y no tiene
  reglas propias. `dailyWage` está en `StandConfig`, pero todavía no se cobra.
- `PedestrianAgent` solo aparece de día. Al anochecer se va caminando, y nadie vuelve hasta la mañana.
- Mientras espera, el cliente también es interactuable: `PedestrianAgent` le pasa todo a `StandController`.
  Caminando vuelve a la layer `Npc`, que la mira ignora.
- La paciencia y los intervalos están en `Data/Config/StandConfig`.
- El NavMesh cubre solo la vereda y lo hornea `Phase1SceneBuilder` en `Scenes/Neighborhood/NavMesh.asset`.
  `autoSyncTransforms` está apagado: sin `Physics.SyncTransforms()` antes de hornear, sale vacío.

## Empleados

- El Armador y el Logístico aparecen con las habilidades `maker` y `logistics`. Las reglas están en clases C# puras (`MakerWork`,
  `LogisticsWork`); `MakerAgent` y `LogisticsAgent` son lo visual. Se arman en `StaffBuilder`.
- Los valores están en `Data/Config/MakerConfig` y `LogisticsConfig`. Sus `dailyWage` están en `0` y, como el del vendedor, no se cobran.
- **Armador:** solo fabrica recetas `ApprovedForSale` de su estación (hoy, la Mesa 1). Hasta que el jugador elige una, hace la más valiosa.
- Los materiales se gastan recién al terminar cada unidad y todos juntos (`SupplyStock.TryTake`, todo o nada): no queda nada a medio gastar
  y puede compartir los insumos con el jugador. Lo que avanza es solo el tiempo.
- Deja lo terminado en `OutputTray`. Con la bandeja llena o sin un insumo, espera.
- **Logístico:** lleva una sola cosa por vez. Sus tareas son `IHaulLine`, en orden de prioridad: `BoxLine` (cajas de la puerta a su banco)
  y `ShelfLine` (de la bandeja a los estantes). Una tarea nueva es otra línea.
- No reserva nada: rehace el plan en cada frame con lo que hay de verdad. Si el jugador se lleva algo antes, busca otra cosa.
- Solo toma cajas de la zona de entrega, y si entran enteras o si queda la mitad o menos de ese insumo (`refillBelow`). Lo que sobra vuelve a la puerta.
- Camina por un árbol de puntos (`WaypointRoute`), no por el NavMesh, que sigue siendo solo de los clientes. No tiene ningún punto en la vereda.
  Al garage entra por la puerta.
- En pausa, termina de entregar lo que lleva y descansa.
- Ninguno de los dos es sólido: no pueden encerrar al jugador ni empujar cosas. La mirada sí los encuentra.
- `ITapOrHold`: con `E`, un toque hace una cosa (`Tap`) y mantener, otra (`Interact`). Soltar antes de completar siempre cuenta como toque.

## Forma de cañitas y volcanes

- `FireworkShape` (`RocketShape`, `FountainShape`) estira las piezas según las cámaras, igual en el banco, mientras se arma, que terminado.
  De ahí salen también el collider, la mecha y la boca: nunca poner esas medidas a mano en otro lado.
- El origen está en la base. `StickOffset` centra la varilla en el `LaunchStand`, y `Width` separa lo que se lleva en la mano.
- Si algo crece, revisar la luz entre estantes (0,55 m) y la separación al terminar en el banco (`outputSpacing`). `ShapeTests` lo comprueba.

## Mano

- `PlayerInteractor` sostiene hasta `SkillTreeService.CarryCapacity` (1 → 2 → 3) cosas con `IsStackable`, hoy solo fosforitos apagados.
  Una caja o un frasco ocupan la mano entera.
- La del frente es la última que se agarró, y es la única que se usa, prende, lanza, exhibe, vende o suelta.

## Insumos, tienda y reparto

- `SupplyStock` (en `GameSession`) guarda cuánto queda de cada insumo. La capacidad está en cada componente (`stockCapacity`)
  y una partida nueva arranca con todo lleno.
- Se descuenta al usar: el cartón al ponerlo en la base, la pólvora por dosis y la mecha al colocarla.
- El descarte devuelve toda la pólvora, y el cartón y los separadores solo si el tubo no estaba cerrado.
- La UI nunca vende: pide con `PackRequested` y `SupplyShop` decide. Precios y packs están en `Data/Packs` y `ShopConfig`.
- **Sin softlock:** el pack de emergencia aparece si falta un insumo, no hay cajas de ese insumo y la plata no alcanza
  para *su* pack, y no queda ningún fosforito aprobado para vender. Compararlo con el pack más barato dejaría trabado a quien solo puede pagar otra cosa.
  Solo cuentan los insumos que trae ese pack: sin separadores se puede seguir con el simple.
- `DeliveryPoint` crea las cajas junto a la puerta y sabe cuáles siguen en juego. `SupplyBatch` tiene la regla de recarga.
- Toda pantalla que use el mouse publica `ModalToggled`: frena al jugador y libera el cursor. `PauseMenuView` es dueña de `Esc`.

## Guardado

- `SaveService` corre antes que todo (`DefaultExecutionOrder(-100)`): carga al abrir la escena y guarda con `F5`,
  desde el menú de pausa, al dormir y al cambiar de día.
- `SaveFile` escribe a un temporal y reemplaza. Un archivo dañado se aparta como `save.json.unreadable` y empieza partida nueva.
- Los nombres de los campos de `SaveData` y de lo que contiene son el formato: al renombrarlos o cambiarles
  el sentido, subir `CurrentVersion` y convertir en `SaveMigration`. Agregar un campo no lo necesita.
- Versión 2: plata en centavos, cámaras, progresión y habilidades. Al abrir una versión 1, cada IP pasa a ser 10 XP.
- Versión 3: estantes y mano. Versión 4: una entrada por estación en `stations`. Versión 5: `launchStand`, lo que quedó en el soporte.
  Versión 6: `maker`, `tray` y `logistics`. Versión 7: el Banco 4 y sus conos, sin campos nuevos.
  Se convierte de a una versión. Lo que ya no tiene lugar al cargar queda sobre la mesa.
- Lo que lleva el Logístico se guarda una sola vez, con él. Al cargar, una caja vuelve a la puerta y un producto, a la bandeja.
- Las habilidades se guardan por `id`, así que un nodo nuevo del árbol no necesita nada más.
- Todo componente nuevo tiene que estar en `ComponentCatalog`; el builder lo completa solo.
- También guarda los fosforitos terminados (por `RecipeSignature`; validez y aprobación se derivan) y lo que está
  a medio armar en la mesa. Uno encendido no se guarda.
- En los tests, `GameObject.Find` con una ruta también devuelve objetos inactivos: mirar `activeInHierarchy`.
- Los tests abren la escena con `TestScene.LoadNewGame()`, que usa otra carpeta: nunca tocar la partida del jugador.

## Controles

- `Interact` = `E` o clic izquierdo, siempre equivalentes. `Ignite` = `F`. `ToggleRecipeBook` = `R`.
  `Pause` = `Esc`. `QuickSave` = `F5`. `Throw` = clic derecho. `Drop` = `G`. `ToggleSkillTree` = `Tab`.
- Páginas del libro, solo mientras está abierto: `1` y `2` para las guías, `3` y `4` para las aprobadas.
- `Esc` cierra primero la pantalla abierta. `Tab` no abre el árbol sobre otra pantalla.
- `IInteractable.GetInteraction` se consulta por frame: no puede generar allocations.

## Arquitectura

- Todo vive en `Assets/_PyroCrafter/`. Namespace `PyroCrafter.<Área>`: Core, Data, Workshop,
  Pyrotechnics, Packaging, NPC, Economy, World, Save, UI, Editor.
- Assemblies: `PyroCrafter.Core` (Core + Data) ← `PyroCrafter.Gameplay` ← Editor y Tests; `PyroCrafter.Core` ← `PyroCrafter.UI`.
  UI nunca referencia Gameplay: solo escucha eventos.
- Las áreas se comunican con `EventBus` y los structs de `GameEvents`.
- Suscribirse en `OnEnable`, desuscribirse en `OnDisable`.
- Los ScriptableObjects son datos de solo lectura. El estado de partida va en clases C# serializables.
- Domain Reload está desactivado al entrar a Play Mode: todo estático mutable se resetea con
  `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]`,
  que no funciona en clases genéricas.
  Marcar el tipo con `[NoAutoStaticsCleanup]` si se limpia a mano; si no, Unity avisa con UAL0010.
- `PoolService` y `AudioService` viven en la escena y se pasan por referencia serializada: no son singletons.
- Todo `ObjectPool` se vacía en `OnDestroy`: Unity guarda su propia lista estática de pools y la recorre en el próximo Play.

## APIs de Unity 6.7

| No usar | Usar |
|---|---|
| `rb.velocity`, `rb.drag` | `rb.linearVelocity`, `rb.linearDamping` |
| `FindObjectOfType`, `FindFirstObjectByType` | referencia serializada; si no, `FindAnyObjectByType` |
| `FindObjectsByType(FindObjectsSortMode)` | `FindObjectsByType<T>()` |
| `GetInstanceID()` | `GetEntityId()` |
| `Input.GetKey` | acciones del Input System (`InputActionReference`) |

- Dentro de `PyroCrafter.*`, escribir `UnityEditor.Editor` completo: `Editor` choca con el namespace.

## Aspecto

- Todo es procedural y lo hace el builder, sin assets externos: `ArtTextures` y `ArtShapes` dibujan los PNG, `ArtMeshes` las piezas
  y `ArtMaterials` tiene la tabla de materiales. `SceneDressing` arma la decoración y `HudBuilder` la interfaz, con su paleta.
- Lo ya creado no se pisa: los PNG se dibujan solo si faltan, y un material se reescribe solo al subir `ArtMaterials.Version`.
  Un prefab se rehace solo si le falta la pieza que se le pasa como `newestPart` a `LoadOrCreatePrefab`.
- Cada área dibuja lo suyo: `GarageBuilder`, `NeighborhoodBuilder` (casas, árboles, autos), `FigureBuilder` (personas) y `FireworkBuilder`
  (los productos, terminados y en su banco). Lo torneado sale de `ArtMeshes.Lathe`. Las mallas se guardan por nombre: al cambiar
  un perfil hay que cambiarle el nombre o borrar la vieja de `Shapes.asset`.
- El barrio es estático y no tiene luces: los faroles pintan su mancha en el piso, y las ventanas prendidas son una sola malla.
- `FigureLook` viste distinto a cada cliente (ropa, pelo, accesorios y altura); `FigureWalk` lo mueve, con respiración en reposo.
- La decoración nunca lleva collider en `Interactable` ni mueve lo funcional: el NavMesh y las posiciones no dependen de ella.
- El cielo es el shader `GradientSky`: sus colores, las estrellas y la niebla salen de `DayNightConfigSO` (día, atardecer y noche).
- `YardAftermath` deja la bruma y las marcas del piso, con un límite fijo. Son del patio, no de cada `PyroEffect`.
- Los avisos de teclas van entre corchetes (`[F] Encender`), separados con `InteractionPromptChanged.Separator`: `PromptView` arma una
  etiqueta por tecla.

## Audio

- La pirotecnia y el encendedor son grabaciones reales. Las originales están en `Audio/raw/`, que nada del juego puede referenciar, y
  `Audio/raw/edit-recordings.mjs` (node + ffmpeg) las convierte en los clips de `Audio/`: siempre los mismos. Unity nunca los escribe.
- Lo demás sale de `SoundSynth` (ruido, senos y filtros) y queda como `.wav` reales en `Audio/`. Es determinista. `SoundBuilder` escribe solo
  los que faltan: para rehacerlos, menú `PyroCrafter/Audio/Draw Every Sound Again`. Un `.wav` cambiado a mano se respeta.
- Un sonido nuevo es un `SoundId` más (siempre al final: el orden es el de `SoundLibrary`) y su receta en `SoundSynth`, o su grabación en
  `SoundBuilder.RecordingOf`.
- `Data/Config/SoundLibrary` es donde se ajusta de oído: volumen, alcance, cuántos a la vez y cuánto varían el tono (±6 %) y el volumen de
  cada sonido. Se puede cambiar en Play y queda. Subir `SoundBuilder.LevelsVersion` vuelve a los valores del código.
- Todos los clips están normalizados a -1 dB: lo que hace más fuerte a uno que a otro es ese volumen. Nunca suena dos veces seguidas la misma variante.
- `AudioService`: `PlayOnce` en un lugar, `PlayFlat` en la cabeza del jugador (premios y rechazos), `PlayLoop` y `PlayHeld`
  (una sola vez, para moverlo o cambiarle el volumen) los devuelve quien los pidió.
  Hasta 22 voces; si no entra otra, cede la más vieja.
- La distancia (volumen y brillo) está en el prefab `SoundSource`. Lo que tiene `reach` usa `SoundSourceFar`, con caída logarítmica desde
  esos metros: explosiones, volcanes y cañitas, que suenan desde su altura real.
- `Settings/Mixer`: lo que suena afuera va por `Outdoors`, que se apaga un poco con el jugador en la casa o el garage (`AudioService.rooms`).
  El compresor del maestro da peso y `MasterLimiter`, junto al `AudioListener`, evita que sature. `MixerBuilder` lo crea solo si falta.
- La cañita sale con `Launch` (la de lluvia, `HeavyLaunch`). El silbido va al final del vuelo y termina 0,13 s antes de abrirse (`PyroEffect.WhistleRest`).
  Arriba, A y B suenan con `SkyBurst`, y la de lluvia, solo con `RainBurst`, que ya trae la bomba, el crepitar y los ecos.
- De menos a más fuerte: fosforito < cañita A/B < bomba < cañita C. `SoundTests` lo cuida.
- El volcán suena con la misma curva que su chorro (`FountainJet.Power`).
- Un aviso de algo que no se pudo hacer va con `NoticeRaised(texto, true)`: así también se oye.
- `NeighborhoodAmbience` cruza pájaros y grillos con `TimeChanged`.
- Los volúmenes (`VolumeSettings`) son de la computadora, no de la partida: van en `PlayerPrefs`. Los tests usan otro `Prefix`.
- No se puede escuchar desde acá: un sonido se revisa por su espectro, su nivel y grabando la mezcla del juego.

## Rendimiento

- `UnityEngine.Pool.ObjectPool<T>` para partículas, proyectiles, chispas y `AudioSource`.
- Sin allocations por frame ni búsquedas en `Update`/`FixedUpdate`. Sin `Resources.Load` en loops.
- Layers y tags solo desde `GameLayers`.
- Luces puntuales de alcance corto y sin sombras. Medir la GPU antes de sumar luces o efectos:
  en una placa integrada, una sola lámpara con sombras cuesta varios milisegundos.
- Lo que no se mueve ni cambia va en los grupos que `MarkFixed` marca como estáticos (static batching está activo).
  Los estantes, las personas, los insumos y los textos quedan afuera.
- Un piso grande se crea con `Underneath`: si se dibuja antes que lo que lo tapa, la placa pinta la pantalla dos veces.
- `PC_RPAsset` no genera las texturas de color ni de profundidad de la cámara. Un shader que las lea tiene que volver a activarlas.
- Niveles de calidad: `PC` es el normal e `Integrated`, el liviano (sin SSAO, MSAA 2x y sombras más simples).
  No commitear `m_CurrentQuality` en `Integrated`. En Play los índices cambian: elegir el nivel por nombre.
- El jugador elige el nivel en la pausa (`GraphicsQuality`, en `Core`). Es de la computadora, como los volúmenes: va en `PlayerPrefs`, por nombre,
  y se aplica antes de cargar la escena. Sin elección, `PC`. Los tests usan otro `Prefix`.

## UI y textos

- uGUI + TextMeshPro. No usar UI Toolkit en el juego.
- Código en inglés; comentarios breves que expliquen el porqué.
- Un texto que puede crecer sin límite va en un `PagedText`; `RecipePages.Split` arma las páginas de recetas aprobadas. Nunca "y N más".
- Textos del jugador en español, siempre desde `GameTextSO`. Excepción: los nombres de componentes y los pasos
  de cada `RecipeGuideSO` viven en su propio asset.

## Flujo de trabajo

- Controlar el Editor con `unity command ... --project-path <proyecto>`; no sumar servidores MCP.
- No editar `.unity`, `.prefab`, `.asset` ni `.meta` como texto.
- Git LFS es solo para binarios (audio, texturas, modelos); nunca para YAML de Unity.
- Si hay skills repetidas, manda el plugin oficial de Unity.
- Cada bloque termina compilando, sin errores en consola y probado en Play Mode.
- No avanzar de bloque ni de fase sin confirmación.

## Fase 1: parámetros aprobados y pendientes

- Un peatón, solo de día: espera 45 segundos y se va si nadie lo atiende.

- DOTween ya está importado, con `DOTween.Modules.asmdef`. `PyroCrafter.Gameplay` usa el núcleo
  y `PyroCrafter.UI` referencia también los módulos.

## Roadmap acordado (Fase 2 en adelante)

- **Productos por etapas**, con 3 versiones por etapa al inicio:
  1. **Fosforito:** 1, 2 o 3 explosiones, en la Mesa 1. Hecho.
  2. **Bomba:** plástico y una luz de color en la punta antes de explotar. 3 versiones, en el Banco 2. Hecho.
  3. **Cañita voladora:** A tranqui, B silbadora y C lluvia en el cielo, en el Banco 3. Hecho.
  4. **Volcán:** simple y de color, en el Banco 4. Hecho.
  5. Más adelante, tortas.
- **Árbol de habilidades** visto desde arriba, en `Tab`, con 3 ramas:
  - *Productos/Taller.*
  - *Eficiencia/Tienda:* velocidad, capacidad de carga 1 → 2 → 3, y desbloquear y ampliar **estantes** con grilla para exhibir.
  - *Empleados:* vendedor vía `IStandOperator`, Armador de la Mesa 1 y Logístico. Hecho. Más adelante, armadores para los otros bancos.
- **Encendedor animado (DOTween):** los arrojadizos (fosforitos, bombas) se podrán encender en la mano y lanzar;
  los de suelo o direccionales (cañitas, volcanes, tortas) se encienden apoyados, con `F`.
- La mezcla sigue siendo libre: se desbloquean piezas y dosis, nunca recetas cerradas.
