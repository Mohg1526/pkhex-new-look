# Showdown+ (PKHeX plugin)

> **Unofficial.** This is a fan-made plugin and download. It is not made, checked or supported by Kaphotics or the PKHeX team, so please don't ask them for help with it. The official PKHeX is at [projectpokemon.org](https://projectpokemon.org/home/files/file/1-pkhex/). It is not connected to Nintendo, Game Freak, The Pokémon Company, Pokémon Showdown or Smogon.
>
> Please don't use it to cheat against other people, and never sell edited Pokémon or save files.

A friendlier way to move teams between Pokémon Showdown and your game, for PKHeX 26.07.07.

## The new look

PKHeX opens in a new, simpler look (inspired by Pokémon Champions). PKHeX keeps running underneath, so everything still works, and **Classic view** (top right) switches back to PKHeX's own window at any time. The choice is remembered. To come back, use **Teams > Switch to the new look**.

- **My Pokémon**: your party, the current box as big tiles, and a quick look at whichever Pokémon you click. Double-click to change it, drag to move or swap, **Add a Pokémon here** on an empty space.
- **Changing a Pokémon** works on a copy. Nothing changes until you click **Save changes**. The tabs are:
  - **Summary**: stats, level, nickname, shiny, gender, and whether PKHeX thinks it's legal (click the badge to see why not).
  - **Training**: EVs with + / − (hold to repeat), click-on-a-bar, Max, and one-click presets. IVs: "All perfect" or set each one.
  - **Moves**: pick a space, then a move. The moves players use most on that Pokémon come first, with how often they're used, like Showdown. Buttons above the list show only **Physical**, **Special** or **Status** moves (in Gen 1–3 games this follows the move's type, as those games do), and you can also filter by type. Each move shows its type, power, accuracy, PP and what it does.
  - **Nature**: a 5 × 5 grid. On Switch games it also sets the real nature, not just the mint (you can turn that off).
  - **Item**: most used first, then sorted into groups (Battle, Berries, Type boosts, Mega & Z, Evolution, Training, Mail). Items that do nothing when held (Poké Balls, medicine, TMs, treasures, evolution stones) are hidden unless you ask to see them.
  - **Ability**: with how often each is picked, and what it does shown on the right. Any ability in HaX.
  - **Tera Type** on Scarlet/Violet.
  - **Ribbons**: every ribbon and mark with PKHeX's pictures, and the title it shows when sent out in battle (Sword/Shield and later). Ribbon and mark titles are from Serebii's lists.
  - **Form** when there's more than one.
- **Teams**: build teams of up to six, saved as Showdown text in `plugins\ShowdownPlus\Teams`. **Paste from Showdown** turns a copied team into a saved team; **Copy for Showdown** goes the other way. **Add team to my game** puts it in your party or boxes, only in empty spaces.
- **Legal | HaX** (in the top bar): switches PKHeX between its normal mode (only what the game allows) and HaX (any ability, any move, stats and bag counts past the limits), right away, no restart. HaX asks first; going back to Legal doesn't. The open screen goes back to My Pokémon, so lists are rebuilt for the new mode. PKHeX starts in whichever mode you picked last (it's PKHeX's own "Force HaX on launch" setting, saved when PKHeX closes).
- **Bag**: pockets on the left (each with its picture on a tile), the items in that pocket in the middle (search box, **+ Add an item**), and the picked item on the right: how many (− / +, 1, 10, Most) and **Hold to take it out of the bag**. Below: **Give me every item**, **Sort A–Z**, **Hold to empty this pocket**, **Undo changes**, **Save bag**. In HaX you can add any item and go past the normal limit. Limits PKHeX itself has: Gold/Silver/Crystal keep each TM in its own space, so TMs can't be taken out again (the screen says so); Scarlet/Violet and Z-A have a space for every item, so "adding" just sets a count. Every item has a picture: the same ones PKHeX's own bag uses (the newer artwork when that game's set has none), and the pocket's picture for the few items PKHeX has no picture for.
- **Trainer**: tabs like the Pokémon editor, and only the ones this game has:
  - **Trainer card**: name, boy/girl, Trainer ID and Secret ID (in the format the game shows), money and play time. Anything the save doesn't keep is left out and listed.
    On Scarlet/Violet you can also change the **trainer card pictures** in your game: the card photo and the icon. Pick a picture from your computer or drop it on a frame; it's cropped from the middle to fit and saved into the game's own picture format (DXT1). **Use the first one again** puts back the picture the save started with. Other players can see your icon online.
  - **Badges**: one button per gym leader (with the badge's name). Tap to give or take it, or **Get every badge**. Gen 1–4, X/Y, Omega Ruby/Alpha Sapphire and Sword/Shield; Gold/Silver/Crystal and HeartGold/SoulSilver show Johto and Kanto.
  - **Points**: BP, coins, Festival Coins, Watts, League Points, Blueberry Points and Z-A Royale points, each with a **Max** button and what it's for.
  - **Extras** (Scarlet/Violet and Z-A): one-click unlocks such as every fly spot, every TM recipe, every TM or every Colorful Screw. Each is tried on a copy first, so ones the save can't do are left out and ones already done say so.
  - Every number is checked before saving ("the highest this game allows is …"), and read back afterwards. Nothing changes until **Save trainer**. **Open PKHeX's trainer window** is still there for map position, dates and records.
- **More**: every other editor PKHeX has for that game, in plain words and grouped into *Your adventure*, *Mini-games and extras* and *For experts*. Only the ones that game has are shown, using PKHeX's own rules.
  - Almost all of them open as new-look pages: a searchable list with the details on the right, or a card of settings, plus one-click buttons ("Catch them all", "Give 99 of each", "Unlock all"). Each page works on a copy: **Save** keeps the changes, **Undo changes** throws them away, and leaving asks first.
  - Rebuilt: Pokédex, Story progress, Box names and pictures, Hall of Fame, Mailbox, Mystery Gifts, Roaming Pokémon, Other game details (Gen 2–5, BDSP), Game clock, Honey trees, Underground, Geonet, Unity Tower, Chatot's voice, Apricorns, Pokéathlon, Battle Revolution gear and passes, Medals, Join Avenue, Global Link, Friend Safari, O-Powers, Poké Puffs, Poké Beans, Pokéblocks, Secret bases (ORAS), Super Training, Pokémon Link, Passersby, the last photo, Festival Plaza, Zygarde Cells, raids (all of Sword/Shield and Scarlet/Violet), Ball stickers, Poffins, Clothes and Donuts.
  - Each page has **Every detail: PKHeX's own window** for the rarer settings. Still PKHeX's windows: X/Y berry fields, Musicals and C-Gear, Legends: Arceus's Pokédex, story progress for Gen 1, Let's Go, BDSP and Z-A, and the expert tools.
- **PKHeX's own windows match**: any PKHeX window opened from the new look (the More tiles, the full trainer editor) is redrawn in the same dark colors: dark title bar, tables, tabs, buttons, boxes and menus. A few Windows parts (date pickers, the small up/down arrows) keep the system look.
- **No more crash reports**: if one of PKHeX's windows can't open a save (for example PKHeX's empty practice save, which is missing money, play time and more), you get a plain message saying why and what to do instead.
- **Save to my game** is PKHeX's File > Export SAV.

New Pokémon start at level 50 with the moves, item and ability players use most, so they're ready to battle. **Add a Pokémon** lists the Pokémon players use most in battles for that game's generation first (from Smogon's ranking), then everyone A–Z.

### Help and safety nets

- **Tour**: the first time, a short tour dims the screen and points at one thing at a time (boxes, party, quick look, Teams, Bag/Trainer/More, Save, Classic view). **? Help** in the top bar shows it again.
- **Hold to release** and **Hold to delete team**: these buttons fill up while held down (about a second) and do nothing on a quick click. Let go early and they drain back. With the keyboard, hold Space; Enter or a screen reader asks first instead.
- **Before and after**: saving changes to a Pokémon first shows it before and after, side by side, with what changed in green (stats show +/−). **Don't show this again** turns it off (`compare=off` in `plugins\ShowdownPlus\settings.txt`; delete that line to get it back).
- **Add team to my game** turns into a progress bar ("Adding 3 of 6…") while each Pokémon is made legal.

### Motion

Small animations make changes easy to follow: the highlight slides between tabs, a space glows when a Pokémon lands in it or a move is picked, the editor grows out of the box space you opened, the big picture leans toward the mouse, a dragged Pokémon tilts as it moves, the Legal badge fades between states, and list pictures fill in over placeholders. All of it turns off when Windows' **Animation effects** setting is off (Settings > Accessibility > Visual effects).

Settings are kept in `plugins\ShowdownPlus\settings.txt`, one per line: `view` (new or classic), `tour` (done once seen), `compare` (off to skip before/after).

### Legal Pokémon

New Pokémon are made **legal** where possible. The plugin asks PKHeX for a real way to get that Pokémon in your game: a wild spot, a gift or a raid, with an earlier evolution if needed. It builds the Pokémon from that, with your trainer name, then puts the moves, item, EVs and ability back on top. If the most-used ability can't be had in that game, it keeps one that can.

Imported Showdown teams get the same treatment, but with a strict rule: a Pokémon is only changed if the legal version is still exactly what was pasted (same nature, ability, IVs, EVs, moves, item, shininess and level). Otherwise it goes in as pasted, and **Not legal · why?** says what PKHeX objects to, usually a move or item that game doesn't have. Event-only gifts are tried last, because they carry the event's trainer name.

### Where the battle data comes from

`ShowdownPlus\Data\battle-data.json` is built into the plugin. PKHeX never goes online for it.

- Usage numbers: [Smogon battle stats](https://www.smogon.com/stats/) (Gen 9: November 2026; Gen 8: October 2022), combined across the main formats. Older games use the closest of these.
- "Popular in battles" (Add a Pokémon): the top 30 of Smogon's November 2026 usage ranking for each generation's OU format (`genNou-0.txt`), Pokémon Champions OU for Legends: Z-A, and BDSP Battle Festival doubles for BDSP. Kept as name lists in `NewLook\BattleData.cs` (`PopularNames`).
- Move power, accuracy, categories and short descriptions, and item and ability descriptions: [Pokémon Showdown](https://github.com/smogon/pokemon-showdown) (MIT licence).

To rebuild it with newer stats, download the same files (Smogon `chaos` JSON files for each format; Showdown's `moves.json`, `items.js`, `data/text/moves.ts`, `data/text/items.ts` and `data/text/abilities.ts`) into one folder, then run:

```powershell
dotnet run --project tools\makedata -c Release -- <download folder> ShowdownPlus\Data\battle-data.json
```

## What it adds

A **Teams** menu at the top of PKHeX, next to Tools:

- **Bring in a team from Showdown...**: a 3-step window.
  1. Copy your team in Showdown (Teambuilder > your team > Import/Export) and click **Paste my team**. Showdown and Pokepaste team links work too.
  2. Check each Pokémon on a card before anything is added. Anything that couldn't be done exactly as written is marked ⚠ in plain words.
  3. Choose your party or a box, then click **Add to my game**. It only uses empty spaces, so nothing in your game gets replaced.

  The last screen has a **Save my game now** button, which runs PKHeX's File > Export SAV.
- **Team Builder...**: build a team of up to 6 from dropdowns, without any Showdown text:
  - Pokémon (type to search), form, nickname, level and shiny.
  - Ability. In HaX mode you can tick "Show every ability".
  - Held item (type to search).
  - Nature, described in plain words (e.g. "Adamant: more Attack, less Sp. Atk").
  - Moves. The lists only show moves the Pokémon can learn, and "Pick moves for me" fills them in.
  - Training (EVs) as presets like "Fast hitter" or "Physical wall", or your own numbers.
  - Tera Type on Scarlet/Violet.

  When you're done, use **Add team to my game**, or **Copy team for Showdown** to paste it into Showdown's "Import from text". You can also paste a Showdown team into the builder to change it.
- **Ctrl+T** (PKHeX's own Import Set from Clipboard) now starts each Pokémon fresh with your trainer info, instead of writing over whatever was open.

Behind the scenes:
- **HaX mode**: abilities are set exactly as written, even ones the Pokémon can't normally have. Without HaX, you get one of the Pokémon's normal abilities and a message saying so. Gen 3 saves can't store a custom ability.
- **Gen 8+ games**: both the real nature and the stat (mint) nature are set. PKHeX on its own only sets the stat nature.

## Installed files

PKHeX loads `plugins\ShowdownPlus.dll` from the folder next to `PKHeX.exe`. Don't put any other .dll from the build into `plugins`. PKHeX loads every .dll it finds there.

The plugin keeps its settings and saved teams in `plugins\ShowdownPlus\` (no .dll files, so PKHeX ignores it).

To remove the plugin, delete `plugins\ShowdownPlus.dll` (and the `plugins\ShowdownPlus` folder if you don't want your saved teams).

## Rebuilding (e.g. after updating PKHeX)

Requires the .NET 10 SDK. Close PKHeX first.

1. In `ShowdownPlus\ShowdownPlus.csproj`, change the `PKHeX.Core` version to match the new PKHeX (e.g. PKHeX 26.12.02 uses `26.12.2`).
2. Build and copy the DLL over the old one:

```powershell
dotnet build ShowdownPlus -c Release
Copy-Item ShowdownPlus\bin\Release\net10.0-windows\ShowdownPlus.dll ..\plugins\ -Force
```

## License

Showdown+ is shared under the GNU General Public License v3.0 or later (see `LICENSE`), the same as PKHeX, which it is built on. Credits for PKHeX, Pokémon Showdown's data and Smogon's stats are in `CREDITS.txt`.

