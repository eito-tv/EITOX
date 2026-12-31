EITOX 0.7.0 — Quick guide
=========================

EITOX is a set of tools for Left 4 Dead 2: mods for Versus, sprays and game settings.
Thanks for using it.

Before you start
----------------
- Windows 10 (1809 or later) or 11, 64-bit. There is no need to install .NET or anything else.
- Left 4 Dead 2 installed (Steam finds it by itself). If it does not show up, go to “Settings” → “Game” → “Choose folder…”
  and choose the one that contains “left4dead2”.
- Windows may show “Windows protected your PC” (SmartScreen) because the installer is not digitally signed yet. If you
  downloaded it from the official link, press “More info” → “Run anyway”.
- Close Left 4 Dead 2 before putting mods in or restoring files.
- EITOX speaks English and Spanish: you can change it in “Settings” → “General”.

Where to start
--------------
1. Sprays: make a spray from a picture (drag, paste or click), try “No background”, text and a border; press “Save and use”
   and it is your spray when you open the game. The first time you remove a background, EITOX asks to download a 176 MB AI
   model (only once; your pictures never leave your PC).
2. My mods: press “Add mods” to get them from the Steam Workshop, or drag a .vpk or .zip file. Select the ones you want and
   press “Put in the game”. The ones that work in Versus say so.
3. Autoexec: change the crosshair, the glows or the keys and press “Save and use”.
4. Repair: press “Check and fix” to know if your game has a problem.
5. Music and sounds: they come from your own game. You turn them off at the bottom left, and the volume is in “Settings” →
   “Sound”.

If something goes wrong
-----------------------
- “Repair” → “Back to the original game” leaves the game as it was before EITOX. Your mods are not deleted.
- EITOX saves a copy of every game file before changing it.

Send feedback
-------------
Open “Feedback” (the radio button, at the bottom left), choose what you want to tell us, write it and press “Copy”. Paste it
in Eito's Discord. If something failed, send what is in “Open history” too.

Where EITOX keeps its data
--------------------------
%LOCALAPPDATA%\EITOX (settings, backups, logs and the AI model if you download it).
If you used an earlier version called “ModLoader”, its data is moved here automatically the first time.

Updates
-------
When it opens, EITOX looks on GitHub for a new version and asks if you want to install it. It installs nothing without your
permission, and your mods and settings stay as they are.

If you open the installer with EITOX already there, it tells you: it does not install it twice. If files are missing, it
offers to repair it.

Uninstalling
------------
The uninstaller asks if you want to delete your EITOX data too. If you delete it, the backups are lost: if you want the game
back to how it was, use “Repair” → “Back to the original game” first.

For advanced users
------------------
“eitox-cli.exe” is installed next to EITOX: a console tool (in Spanish) to detect the game, diagnose and turn the Versus pack
on or off (eitox-cli detect | diagnose | library | versus). You do not need it.

EITOX is an independent project: it is not an official product of Valve or Turtle Rock Studios.
The source code is at https://github.com/eito-tv/EITOX.
