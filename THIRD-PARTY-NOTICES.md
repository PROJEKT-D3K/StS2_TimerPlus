# Third-Party Notices

This repository contains material that originates from third parties.
The parts listed below keep their original licenses and copyright holders.

## Sts2 Mod Templates (`Alchyr.Sts2.Templates` 2.5.3)

The project scaffold was generated from the "Slay the Spire 2 Content" template
created by Alchyr and is used under the MIT License.

- Project: <https://github.com/Alchyr/ModTemplate-StS2>
- Package: <https://www.nuget.org/packages/Alchyr.Sts2.Templates/2.5.3>

The following files in this repository originate from that template. Some of
them have been modified since they were generated.

- Project and build configuration: `TimerPlus.csproj`, `Sts2PathDiscovery.props`,
  `export_presets.cfg`, `project.godot`, `TimerPlus.sln.DotSettings`,
  `.gitattributes`, `.gitignore`
- Starter code: `timertestCode/MainFile.cs` (entry point),
  `timertestCode/Extensions/StringExtensions.cs`,
  `timertestCode/Cards/timertestCard.cs`,
  `timertestCode/Powers/timertestPower.cs`,
  `timertestCode/Relics/timertestRelic.cs`
- Placeholder assets: the images under `TimerPlus/images/`,
  `TimerPlus/mod_image.png`, and the `.import` files generated for them
- Placeholder localization: `ancients.json`, `card_keywords.json`,
  `cards.json`, `powers.json`, `relics.json` and `static_hover_tips.json`
  under `TimerPlus/localization/eng/`

### MIT License

Copyright (c) Alchyr

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

## Components the Mod Is Built Against

These components are not part of this repository and are not shipped inside
the mod package. Each keeps its own license.

| Component | Version | License | Copyright | Project |
|---|---|---|---|---|
| BaseLib (`Alchyr.Sts2.BaseLib`), installed by players as a separate mod | 3.4.10 | MIT | Alchyr | <https://github.com/Alchyr/BaseLib-StS2> |
| `Alchyr.Sts2.ModAnalyzers`, build-time analyzer only | 0.2.1 | MIT | Alchyr | <https://github.com/Alchyr/Sts2ModAnalyzers> |
| Godot .NET assemblies (`Godot.NET.Sdk` / `GodotSharp`), shipped with the game | 4.5.1 | MIT | Godot Engine contributors | <https://github.com/godotengine/godot> |
| Harmony (`0Harmony.dll`), shipped with the game | 2.4.2 | MIT | Andreas Pardeike | <https://github.com/pardeike/Harmony> |
