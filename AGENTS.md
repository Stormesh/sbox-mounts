# Project Rules: Risk of Rain 2 Mount for s&box

## Architecture & Readability
- Keep every file small, modular, and easy to read.
- Prefer straightforward C# (explicit `foreach` loops, clear variable names) over abstractions or dense LINQ.
- Only implement the exact milestone requested. Never scaffold future features.
- Add concise comments for Unity-to-Source 2 coordinate conversions (Unity left-handed Y-up -> s&box right-handed Z-up).

## Base Mount & Scope
- Extend the existing base `Unity` mount in `sbox-mounts`. Do NOT use `AssetsTools.NET`.
- Never guess RoR2 asset names, shader keys, or prefab paths. If the exact data isn't provided in the prompt or found in the repo, STOP and ask the user to inspect it in AssetRipper/ILSpy.

## Tooling & Token Discipline
- Do NOT fetch `https://sbox.game/llms.txt` or `https://sbox.game/api` homepages. Only fetch a specific class/subpage URL if you already know it.
- Use `context7_query-docs` (`/risk-of-thunder/r2wiki`) ONLY when explicitly asked to check a RoR2 modding/wiki concept.
- Maximum 2 doc/search attempts per unknown. If still unsure, stop and report what is missing.

## Superpowers Workflow
Before responding to any coding, planning, or debugging task, check your available skills and load the `using-superpowers` skill first. Follow its mandatory workflow rules (such as `brainstorming` before building new features and `systematic-debugging` before fixing bugs).
