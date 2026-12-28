# CLAUDE.md (repository root)

The project lives in `codigo/`. Its rules, build commands, tests and architecture are in `codigo/CLAUDE.md`:

@codigo/CLAUDE.md

## Repository notes

- This is a **private** GitHub repository (it was public until December 2026) under the PolyForm Noncommercial License 1.0.0 since 2026-12-01 (MIT before; © 2026 Víctor Hipp Murcia and Santiago Pablo Fragio Moreno, co-owners — Víctor lead author, Santiago co-author; Required Notice in `LICENSE` names both; Andrés Calero Panadero was removed from the notices on 2026-12-11 (the three-party co-ownership draft was never signed and the tools credited to him were not his); commercial licences and contribution assignments: victor.hipp@proton.me). Never commit client drawings, reports, project or client names, names of people from client projects, `Pruebas/` or `FIRMAS_*.json`. The only people named are the authors and contributors in the README section «Autores y colaboradores» / «Authors and contributors», each with their consent; commits that credit them use the email of their GitHub account.
- `codigo/familias_uniones/*.rfa` are Autodesk library families and are ignored by Git. On a fresh clone, only `codigo/preparar_pc.ps1` (with `codigo/buscar_familias.ps1`) looks for the missing ones (`-Familias <folder>`, `REVITAUTOMATION_FAMILIAS`, then `C:\ProgramData\Autodesk\RVT <year>\Libraries`), and `preparar_pc.ps1` copies what it finds into `familias_uniones` (local only). Since 2026-12-15 `crear_instalador.ps1` **never packages any Autodesk content** (user decision: no `.rfa`, `.rte`, `.rft`, `.rvt` or Revit DLLs in the installer; it fails if one is found in the package; `-SinFamilias`/`-Familias` are accepted and ignored). `crear_instalador.ps1`'s check for this PC's data in the package skips generic account names such as «Administrador», which appear in the installer's own texts.
- `Instalar_TraceBIM.exe` is generated at the repository root and ignored by Git. It must never contain Autodesk files (checked by `crear_instalador.ps1`).
- User documentation lives in `docs/en/` and `docs/es/`. When behaviour changes, update both languages together; specifications stay in `codigo/docs/ESPEC_*.md` (Spanish).
- Committing a clean state before editing code gives a restorable point in Git history, in addition to the backup step described in `codigo/CLAUDE.md`.

## Working copies on the owner's USB drive (since 2026-12-15)

- Work only on the USB drive, never on the office PC's disk. The working copy is `D:\Proyectos\TraceBIM\TraceBIM` (a full copy of the repository, with `.git`).
- Saved states sit next to it as `D:\Proyectos\TraceBIM\TraceBIM-DD-MM-YYYY` (day-month-year, e.g. `TraceBIM-14-12-2026`), at most one per day. Save one **only when the user says so**, normally at the end of the day: `robocopy <working copy> <dated folder> /E`, then check that the file count matches. Never create, change or delete a dated folder otherwise. They replace the `robocopy` backups to the Desktop described in `codigo/CLAUDE.md`.
- The drive is exFAT (no ownership): run Git as `git -c safe.directory=* …` rather than adding entries to the PC's global Git configuration.
- Leave nothing on the PC: no backups, scratch copies or deleted-file folders on the Desktop. Temporary files go to the session scratchpad and are deleted when done.
- **Installer after every finished change** (user decision of 2026-12-15): whenever a fix or feature is finished, run `codigo/crear_instalador.ps1` (tests + five years + package) so `D:\Proyectos\TraceBIM\TraceBIM\Instalar_TraceBIM.exe` is always the current version, and tell the user its time stamp. Only that one copy exists (the script deletes the build copies); if it is locked by an open installer window, say so.
- **Reports to the drive, on every user message.** Each time the user writes, before anything else, copy any new or updated report from `%LOCALAPPDATA%\CadMepRevit` to `D:\Proyectos\TraceBIM\Recursos\Informes` (user decision of 2026-12-15; the program keeps writing them where it always has, no code change):
  `robocopy "$env:LOCALAPPDATA\CadMepRevit" "D:\Proyectos\TraceBIM\Recursos\Informes" *.txt /E /XO /XF indice_familias.txt` (exit codes below 8 are success). Mention it only if new reports were copied. The reports name client drawings: they stay on the drive and never go into the repository.
