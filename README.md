# ControlGroups for Meitou — 0.1.0-test5

Control groups on the number keys, as in strategy games. A C# code mod for the [Meitou](https://github.com/VlcekM/MeitouClient) client of Kenshi, 0.63.x (it does not run on the original Kenshi or RE_Kenshi).

| Keys | Action |
|---|---|
| Ctrl + 0–9 | Save the selected characters as a group |
| 0–9 | Select the group |
| 0–9 twice | Select the group and move the camera to it |
| 0–9 held for 0.5 s | The game's own squad member of that number |
| Alt + 0–9 | Delete the group |
| Ctrl + Shift + any key | Save an extended group on that key |
| Shift + that key | Select the extended group (twice: with the camera) |
| Alt + Shift + that key | Delete the extended group |

- A key without a group works as in the game.
- The groups are saved with the game, in each character's own record, so they follow it through squads. A character may be in several groups.
- The keys are left alone in text boxes, dialogues, modal windows and the build mode.
- The game's own Kenshi has [RTS Control Groups](https://steamcommunity.com/sharedfiles/filedetails/?id=3765378462) by Mineomi (RE_Kenshi). This mod has the same keys and is written anew; it holds none of its code.

## Install

Copy the `ControlGroups` folder into `Kenshi/mods`, enable it in the Meitou launcher, start with **Play** and load the save from the menu.

## Build

`dotnet build src/ControlGroups.csproj -c Release`; the mod folder is `mod/ControlGroups` plus `ControlGroups.dll`.

Tests, without a window, on the game's own interface code: `cd tests && dotnet run -c Release -p:Meitou=<MeitouClient checkout> -- <Kenshi>/data`.

Log lines start with `CG_`.

License: GPL-3.0.
