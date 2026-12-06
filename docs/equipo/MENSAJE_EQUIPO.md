# Mensaje para el canal del equipo

> Copiar y pegar tal cual en el canal **después** del push y de dar acceso de escritura a todos.

---

**EITOX: cómo trabajamos a partir de ahora**

📍 **Dónde está cada cosa** — repo `eito-tv/EITOX` (privado). Reglas: `docs-proyecto/FLUJO_TRABAJO.md`. Tu guía: `docs-proyecto/PARA_<tu nombre>_FLUJO.md`. Estado y pendientes: `ESTADO.md`. Decisiones abiertas: `DUDAS.md`. Qué hizo cada uno: `docs/cambios.md`.

📖 **Leer una vez** — `AGENTES.md` y `docs-proyecto/FLUJO_TRABAJO.md`.

▶️ **Al empezar** — `git status -sb`, `git fetch`, `git pull --ff-only` y leer lo nuevo de `docs/cambios.md`. Si vas a tocar algo grande, avisa aquí antes.

⏹️ **Al terminar (lo más importante)** — `dotnet test` en verde, commits solo con tus archivos (`git add <ruta>`, nunca `-A`), entrada ARRIBA en `docs/cambios.md`, `git pull --ff-only`, `git push` y comprobar que no quedas `ahead`.

🚫 **Nunca** — `push --force`, `reset --hard` ni borrar cambios de otro · probar sobre tu juego real sin respaldo (usa `MODLOADER_DATA`) · borrar archivos sin papelera · tocar líneas ajenas de `gameinfo.txt` · subir VPK, respaldos, `build/`, IDs o rutas personales · funciones con ventaja · publicar sin avisar.

🤖 Si no usas Claude Code, pide a tu agente que lea `AGENTS.md` al empezar cada sesión.
