# RuneDefense — instructions for agents

Unity 6.6 MR Tower Defense for Meta Quest 3 (coursework, defence = APK on a headset).

## Read first
- `docs/PROJECT.md` — scope, hard constraints, current status.
- `docs/GAMEPLAY.md` — design numbers (units, enemies, waves, economy, gestures).
- `docs/ARCHITECTURE.md` — code layout, key types, performance rules.
- `docs/TECH_SETUP.md` — editor path, packages, Unity settings, build commands.
- `docs/TASKS.md` — weekly plan, subagent split, risks.
- `docs/DECISIONS.md` — ADRs; add one for every non-trivial decision.

## Environment facts
- Editor: `D:\UnityALL\6000.6.4f1\Editor\Unity.exe` (Hub-managed). 6000.6.7f1 is NOT hub-registered.
- Project path contains a space: `D:\Projects\Rune defence` — always quote.
- Android Build Support may be missing/installing; check
  `D:\UnityALL\6000.6.4f1\Editor\Data\PlaybackEngines\AndroidPlayer` before trying a build.
- Meta XR packages come from `https://npm.developer.oculus.com/` via scoped registry, versions 209.x.

## Non-negotiables
- 72 FPS stable on Quest 3. No realtime shadows, no skinning, no per-frame allocations.
- Game fully playable with hands only; controllers are fallback.
- UI/content strings in Russian; code, identifiers, comments in English.
- Do not add packages without recording the reason in `docs/DECISIONS.md`.
- Do not rewrite user files or `ProjectSettings` by hand while Unity is importing.

## Concurrency rules
- Only one agent may drive the Unity Editor / Unity MCP at a time.
- Subagents may write files under `Assets/_Project/**` and `docs/**`, but must not open scenes,
  build, or run the editor. The main agent compiles and verifies.
- Before writing to the project folder, check for running Unity processes:
  `Get-CimInstance Win32_Process -Filter "Name='Unity.exe'"`.

## Verification loop
1. `-batchmode -quit -projectPath ... -logFile <log>` → grep `error CS`, `Failed to resolve`.
2. Play in Editor with `DebugKeyboardInput` (no headset).
3. Build APK, `adb install -r`, run on device, check OVR Metrics Tool for 72 FPS.
4. Any visual change → screenshot/render, look at it before calling it done.

## Code style
- Namespaces: `RuneDefense.Gameplay.*`, `RuneDefense.MR.*`, `RuneDefense.UI.*`, `RuneDefense.Editor`.
- One public type per file, file name == type name.
- Data via ScriptableObject, never hardcoded numbers in MonoBehaviours.
- Gameplay assembly must not reference Meta packages (keep it engine-only).

## Encoding hazard
- Never rewrite C# files containing Cyrillic with PowerShell (`Set-Content`, `-replace` + write).
  Windows PowerShell 5.1 reads UTF-8 as ANSI and double-encodes Russian text; the file is silently destroyed.
  Use the editor/write tool instead. If a file is already broken, it shows `Р“РѕР±...` or `???`.
