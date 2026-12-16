# Dice Knight (주사위 기사) — Unity port, run as a Claude Code Game Studios project

Turn-based roguelite: roll dice, drag them into lane attack slots or the defense slot, knock out monsters stacked on square tiles.
Source of truth for rules: the web prototype `../dice-knight/index.html` (`<script id="logic">`) and `../dice-knight/test.mjs`, ported to `Assets/Scripts/Core/Rules.cs`.

## Technology
- Unity 6000.6.7f1, Built-in pipeline, no extra packages. Scene is built from code by `Boot.cs` (one empty scene).
- World-space presentation with one orthographic camera; 3D physics only for dice. Korean text uses bundled `Assets/Resources/Fonts/NotoSansKR-Regular.otf` (OFL).
- Build: `Unity.exe -batchmode -quit -projectPath . -executeMethod BuildTools.BuildWin -logFile build.log` → `Build/DiceKnight.exe`.
- Rules self-test: `Unity.exe -batchmode -quit -projectPath . -executeMethod RulesTest.Run -logFile test.log` (asserts + balance bot).
- Visual QA: `Build/DiceKnight.exe -autoshot <abs dir>` writes consecutive frames of each presentation beat.

## Studio setup (user 2026-12-16)
- Main session Opus = producer/coordinator. Directors (creative-director, technical-director, art-director) pinned to `fable` = advisors. All other agents `sonnet` = workers. Searches use Explore on `sonnet` (user 2026-12-17). Main calls the Fable `advisor` before committing to an approach and before declaring done.
- Automation is **autonomous** (project.yaml): the user delegated design development ("알아서 디벨롭"). Do not ask before writing files inside this project; log decisions in `design/decisions.md`.
- Workers own the files their brief names, never build; the coordinator merges and builds once per batch, then runs one QA window.
- No hitstop (user removed it in an earlier project). Avoid a generic "AI" look in UI and fonts.

## Coordination Rules
@.claude/docs/coordination-rules.md
