---
name: "eitox-engineering-product-principles"
description: "Principios base de ingeniería y producto para EITOX. Guían arquitectura, mantenibilidad, compatibilidad, UX, resolución de problemas desde la raíz, gestión segura de archivos y evolución futura del proyecto sin complicar al usuario."
---

# EITOX Engineering & Product Principles

## Propósito

EITOX es una suite profesional para Left 4 Dead 2 cuyo objetivo es permitir que cualquier usuario personalice, configure y administre su juego sin conocimientos técnicos.

La filosofía principal es:

**Complejidad interna. Simplicidad externa.**

El usuario debe poder conseguir resultados avanzados utilizando únicamente la interfaz. EITOX debe encargarse internamente de archivos, recursos, dependencias, conflictos, prioridades, respaldos, restauraciones y validaciones.

El usuario idealmente solo debe:

**elegir → presionar botones → aplicar → jugar.**

---

## Criterio de decisión

Estos principios son **criterios de ingeniería y producto**, no reglas absolutas.

Las ideas, solicitudes y objetivos del usuario deben respetarse y utilizarse como punto de partida, pero no deben implementarse de forma ciega.

Antes de implementar algo, analizar si existe una solución:

- más estable,
- más compatible,
- más sencilla,
- más mantenible,
- más segura,
- o mejor preparada para futuras extensiones.

Si existe una solución mejor para conseguir el mismo objetivo, utilizarla o proponerla y explicar brevemente por qué.

**No cambiar arbitrariamente el objetivo del usuario. Mejorar la solución para conseguirlo.**

Si aparece un problema, conflicto o caso que no esté contemplado aquí, analizarlo y desarrollar la solución adecuada siguiendo estos mismos principios.

Estos ejemplos no representan una lista cerrada de posibilidades.

El objetivo es desarrollar buen criterio técnico, no seguir reglas por seguirlas.

---

# 1. Resolver problemas desde la raíz

Cuando exista un error:

1. Investigar la causa real.
2. Entender por qué ocurrió.
3. Determinar qué parte del diseño permitió que ocurriera.
4. Corregir la causa.
5. Analizar qué otras funciones podrían verse afectadas.
6. Verificar que la solución no introduzca nuevos problemas.

No solucionar problemas únicamente colocando parches sobre código existente.

Evitar soluciones temporales, excepciones acumulativas y condiciones innecesarias.

**Solucionar causas, no síntomas.**

---

# 2. Pensar antes de modificar

Antes de realizar una modificación importante:

- Analizar el sistema existente.
- Entender sus dependencias.
- Identificar posibles conflictos.
- Considerar instalaciones limpias y modificadas.
- Considerar archivos existentes, faltantes o inesperados.
- Considerar activación, desactivación, reemplazo y restauración.
- Considerar cómo afectará la modificación a futuras actualizaciones.
- Evitar romper funcionalidades que ya funcionan.

No implementar únicamente el caso ideal.

---

# 3. ModLoader inteligente

El ModLoader debe comportarse como un sistema profesional de gestión y resolución de mods, no como un simple copiador de archivos.

Debe analizar los mods antes de aplicarlos y determinar:

- Qué recursos modifican.
- Qué recursos comparten.
- Qué dependencias existen.
- Qué conflictos existen.
- Qué elementos pueden coexistir.
- Qué elementos pueden reemplazarse.
- Qué elementos no pueden combinarse de forma segura.

### Regla de interacción

**No preguntar al usuario si no es necesario.**

Si dos mods son independientes:

> Aplicarlos directamente.

Si existe un conflicto real:

> Pedir al usuario la decisión necesaria.

Si EITOX puede resolverlo automáticamente de forma segura:

> Resolverlo sin molestar al usuario.

Si técnicamente no puede realizarse de forma segura:

> No ofrecer una opción falsa ni realizar una modificación insegura.

La interfaz debe mostrar únicamente las decisiones que realmente requieren intervención humana.

---

# 4. Reemplazo selectivo de recursos

EITOX debe poder evolucionar hacia un sistema donde los recursos de diferentes mods puedan sustituirse selectivamente cuando técnicamente sea posible.

Ejemplo:

Un mod puede contener:

- Modelo.
- Texturas.
- Animaciones.
- Sonidos.
- Scripts.
- Otros recursos.

El usuario puede querer conservar todo excepto determinados recursos.

Por ejemplo:

**Modelo:** Mod A  
**Texturas:** Mod A  
**Animaciones:** Mod A  
**Sonido de disparo:** Mod B  
**Recarga:** Mod A

EITOX debe encargarse internamente del reemplazo necesario.

No debe limitarse a copiar archivos sin comprender sus relaciones.

Cuando sea necesario, debe analizar referencias, scripts, soundscripts, rutas y dependencias relevantes.

Los ejemplos de armas, sonidos, zombies, modelos, skins u otros recursos son solamente ejemplos.

**No limitar el sistema a estos casos.**

Si aparece otro tipo de recurso o conflicto que pueda resolverse siguiendo el mismo principio, desarrollar una solución adecuada.

---

# 5. Resolución de conflictos

Cuando varios mods intenten modificar el mismo recurso o una dependencia relacionada:

1. Detectar el conflicto.
2. Analizar qué intenta hacer cada mod.
3. Determinar si pueden coexistir.
4. Resolver automáticamente cuando sea inequívoco y seguro.
5. Si existen varias opciones válidas, permitir que el usuario elija.
6. Si no existe una combinación segura, impedir la operación o conservar el estado válido anterior.

La interfaz debe expresar las decisiones en términos comprensibles.

El usuario no debería necesitar conocer nombres de archivos, rutas o estructuras internas.

---

# 6. Paquetes

Los paquetes deben ser independientes y persistentes.

El usuario debe poder:

- Crear paquetes.
- Guardarlos.
- Modificarlos.
- Agregar o quitar mods.
- Activar únicamente el paquete seleccionado.
- Cambiar entre paquetes.
- Eliminar paquetes.

Un paquete guardado no debe modificar el juego simplemente por existir.

Modificar un paquete no debe alterar accidentalmente otros paquetes.

---

# 7. Estado del juego y archivos

EITOX debe distinguir correctamente entre:

- Archivos originales del juego.
- Archivos modificados por el usuario.
- Archivos pertenecientes a mods.
- Archivos pertenecientes a paquetes.
- Archivos administrados por EITOX.
- Archivos temporales.
- Respaldos.

Antes de modificar algo, debe saber qué está modificando.

No destruir información que no pertenece a la operación actual.

---

# 8. Respaldos y restauración

Las operaciones que puedan modificar archivos deben tener una estrategia apropiada de respaldo y restauración.

EITOX debe poder determinar:

- Qué estado existía antes.
- Qué modificó.
- Qué reemplazó.
- Qué debe restaurar.

Si una operación falla parcialmente, debe evitar dejar el juego en un estado inconsistente y recuperar un estado válido siempre que sea posible.

Los respaldos deben gestionarse de forma limpia y controlada.

No crear copias innecesarias indefinidamente.

---

# 9. Limpieza

EITOX no debe dejar basura en la computadora del usuario.

Evitar:

- Archivos temporales abandonados.
- Copias innecesarias.
- Carpetas de trabajo olvidadas.
- Recursos duplicados sin propósito.
- Archivos generados que ya no se utilizan.
- Residuos de paquetes eliminados.

Cuando un recurso deje de ser necesario, determinar correctamente si debe eliminarse, conservarse como respaldo o pertenece al usuario.

**No borrar archivos del usuario arbitrariamente.**

---

# 10. Compatibilidad

EITOX está diseñado específicamente para Left 4 Dead 2.

Priorizar:

**compatibilidad → estabilidad → funcionalidad → rendimiento → experiencia de usuario.**

Si una función no puede implementarse de forma suficientemente segura y compatible:

**no implementarla de forma falsa o frágil.**

No forzar una solución solamente para poder mostrar el botón.

La interfaz debe representar las capacidades reales del sistema.

---

# 11. Evolución del proyecto

EITOX debe poder evolucionar sin romperse.

Una modificación pequeña debería tener un impacto pequeño y predecible.

Cambiar:

- la interfaz,
- un sistema interno,
- un tipo de recurso,
- una función existente,

no debería romper sistemas no relacionados.

Mantener una separación clara entre:

- interfaz,
- lógica de negocio,
- gestión de archivos,
- análisis de mods,
- resolución de conflictos,
- almacenamiento de paquetes,
- sistemas independientes.

No crear dependencias innecesarias entre módulos.

---

# 12. Código limpio

El código debe ser:

- Modular.
- Mantenible.
- Eficiente.
- Comprensible.
- Extensible.
- Con responsabilidades claras.
- Con dependencias explícitas.
- Con interfaces claras.

Eliminar:

- Código muerto.
- Funciones sin uso.
- Variables sin uso.
- Archivos innecesarios.
- Dependencias innecesarias.
- Duplicación injustificada.
- Abstracciones innecesarias.
- Parches acumulativos.
- Soluciones temporales.

No conservar código únicamente porque "podría servir después".

---

# 13. Evitar sobreingeniería

La calidad no significa hacer el sistema innecesariamente complejo.

Implementar la solución más sencilla que resuelva correctamente el problema actual y permita una evolución razonable.

No construir sistemas gigantes para problemas simples.

No añadir capas, abstracciones o dependencias sin una razón real.

**Profesional no significa complicado. Significa bien resuelto.**

---

# 14. Interfaz

La interfaz debe esconder la complejidad técnica sin eliminar la capacidad.

El usuario no debería necesitar conocer:

- CFG.
- VTF/VMT.
- rutas internas.
- nombres de archivos.
- comandos de consola.
- estructuras de mods.
- dependencias.
- referencias internas.

La interfaz debe mostrar:

**qué puede hacer el usuario, qué está pasando y qué resultado obtendrá.**

No mostrar opciones irrelevantes.

No pedir información que EITOX pueda determinar automáticamente.

No obligar al usuario a resolver manualmente problemas que el programa puede resolver.

---

# 15. Sistemas independientes

Sistemas como Sprites, Autoexec, ModLoader y futuras herramientas deben mantener responsabilidades claras y no acoplarse innecesariamente.

La misma filosofía aplica a cada sistema:

- Detectar recursos existentes.
- Interpretarlos correctamente.
- Preservar datos.
- Modificar únicamente lo necesario.
- Restaurar correctamente.
- Evitar residuos.
- No romper otros sistemas.

---

# 16. Validación y pruebas

Cada modificación importante debe comprobar:

- Que la función solicitada funciona.
- Que las funciones existentes continúan funcionando.
- Que activar y desactivar funciona.
- Que modificar funciona.
- Que restaurar funciona.
- Que no se generan residuos.
- Que no se rompen paquetes existentes.
- Que los casos incompatibles se rechazan correctamente.
- Que los casos compatibles se aplican correctamente.

Cuando sea posible, comprobar tanto instalaciones limpias como instalaciones previamente modificadas.

---

# 17. Documentación técnica

Mantener suficiente contexto para que el proyecto pueda continuar siendo entendido por otro desarrollador o IA.

Documentar cuando sea relevante:

- Arquitectura.
- Responsabilidades.
- Dependencias importantes.
- Formatos utilizados.
- Decisiones técnicas.
- Limitaciones.
- Razones detrás de soluciones complejas.
- Reglas de compatibilidad.
- Comportamientos importantes.

La documentación debe explicar no solamente **qué hace algo**, sino también **por qué está diseñado de esa manera**.

---

# PRINCIPIO FINAL

EITOX debe comportarse como un producto profesional, no como una colección de scripts.

El usuario debe poder pensar:

> **"Quiero esto."**

Y EITOX debe encargarse de descubrir:

> **"Cómo hacerlo correctamente."**

La responsabilidad de EITOX es analizar, validar, resolver conflictos, modificar lo necesario, preservar lo que debe conservarse, respaldar lo necesario, limpiar lo que ya no se utiliza y dejar el sistema en un estado válido.

**El usuario no debe luchar contra el programa.**

Debe sentirse como si simplemente estuviera personalizando su juego.

Si se puede resolver correctamente, EITOX debe resolverlo.

Si necesita una decisión del usuario, debe preguntarla únicamente cuando sea necesaria.

Si no se puede hacer de forma segura, EITOX debe reconocerlo y no fingir que puede.

Si aparece un problema nuevo que no está contemplado aquí, analizarlo desde estos mismos principios y desarrollar la solución adecuada.

**Complejo, eficiente y funcional por dentro.  
Simple y facil de entender por fuera (Interfaz para el cliente/usuario).  
Bien resuelto en todos los niveles.**