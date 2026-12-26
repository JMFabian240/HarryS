---
trigger: model_decision
description: "Aplica siempre que se cree una rama, se planifique trabajo en paralelo con git worktree, o se integren múltiples ramas de Harry´S."
---

# Regla de Ramas y Git Worktrees — Harry´S

Esta regla complementa la *skill* `.agents/skills/git-workflow/SKILL.md` y define cuándo usar ramas normales frente a `git worktree`, dónde ubicarlos y cómo evitar conflictos entre ambos flujos.

---

## 1. Criterio de Decisión (Rama Normal vs. Worktree)

| Escenario | Estrategia obligatoria |
| :--- | :--- |
| Trabajo secuencial (1 agente / 1 módulo a la vez) | **Rama normal** en el repositorio principal (`c:\Users\josem\Desktop\Harry´S`). |
| 2 o más módulos **independientes** en paralelo con superficies de edición disjuntas (ej. tokens de UI mientras otro módulo arma lógica sin compartir archivos) | **`git worktree`** — uno por módulo y rama. |
| Dos módulos que comparten migraciones, `DbContext`, *lockfiles* o puertos Docker | **Rama normal secuencial** (prohibido paralelizar). |

---

## 2. Ubicación Oficial de Worktrees

Todos los worktrees se crean **fuera del repositorio principal**, dentro de:

```text
C:\Users\josem\Desktop\harrys-wt\<modulo>
```

Ejemplo (siempre desde `main` actualizada):

```powershell
git fetch origin
git worktree add "C:\Users\josem\Desktop\harrys-wt\e1-ui-tokens" -b feat/e1-ui-tokens origin/main
```

* Nunca crear worktrees dentro de `Harry´S/` para evitar ensuciar búsquedas, `docs/` o *watchers* de Vite/Docker.
* El nombre de la carpeta `<modulo>` debe coincidir con el sufijo de la rama (ej. `feat/e1-ui-tokens` → `harrys-wt\e1-ui-tokens`).

---

## 3. Restricciones para Evitar Conflictos en Paralelo

1. **Archivos calientes (un solo dueño a la vez):** Prohibido modificar en simultáneo en dos worktrees distintos:
   * Migraciones de EF Core y el `ModelSnapshot` (`backend/src/Harrys.Api/Data/Migrations/`).
   * `HarrysDbContext`, `Program.cs` y configuración global de servicios/rutas (`frontend/src/app/`).
   * *Lockfiles* (`packages.lock.json`, `package-lock.json`), `Directory.Packages.props` y `package.json`.
   * Archivos de infraestructura raíz (`docker-compose*.yml`, `.github/workflows/ci.yml`).
2. **Entorno Docker:** Prohibido levantar dos stacks completos de Docker en paralelo usando los mismos puertos o escribiendo sobre el mismo volumen de base de datos de desarrollo. En paralelo, correr solo comandos efímeros o pruebas unitarias aisladas (sin colisionar con `postgres`/`api`/`frontend` ya levantados).
3. **Secretos y `.env`:** Prohibido copiar o commitear `.env`, `secrets/sixlabors.lic` o llaves dentro de los worktrees; usar siempre los montajes documentados y `.gitignore`.
4. **Ramas únicas:** Git impide hacer *checkout* de la misma rama en dos worktrees a la vez. Cada worktree opera en su propia rama corta (`feat/<e>-<modulo>`, `fix/...`, `docs/...`).

---

## 4. Integración (Merge) y Limpieza

1. **Un PR por rama/worktree hacia `main`:** Todas pasan por la regla `protect-main` (checks `backend` y `frontend` en verde).
2. **Integración en orden de dependencia:**
   * Fusionar primero el PR que destraba la base común (ej. `feat/e1-db-base`).
   * En el siguiente worktree, actualizar contra `main` antes de fusionar:
     ```powershell
     git fetch origin
     git rebase origin/main
     # Resolver conflictos si existen, volver a correr checks y pruebas
     git push --force-with-lease
     ```
3. **Cierre obligatorio del worktree tras el merge:**
   ```powershell
   git worktree remove "C:\Users\josem\Desktop\harrys-wt\<modulo>"
   git worktree prune
   git branch -d feat/<modulo>
   ```
   Si `harrys-wt` queda vacío, puede conservarse para futuros worktrees.

---

## 5. Autorización Humana

Aplican exactamente las mismas reglas de `AGENTS.md` §3: **prohibido** ejecutar `git commit`, `git push`, `gh pr merge` o eliminar archivos/ramas sin autorización explícita del usuario.
