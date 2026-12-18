# SPEC: Skerry launch film, storyline A "The island holds"

GOAL:    The viewer understands that one small island at the top of Windows handles music, focus,
         agents, copies and battery, sees it wear seven looks, and remembers the name Skerry.
OUTPUT:  HyperFrames, 1920 x 1080, 60 fps.
TIME:    30.0 s x 60 = 1800 frames. Music "South Waves" (Mixkit) from 2.087 s of the track: 115 BPM,
         one beat = 0.5217 s; the film is laid out in beats (shot lengths below are 4 beats = 2.087 s).
         Cuts (s): 0, 2.087, 4.174, 6.261, 8.348, 10.435 (name), 14.608 (timers), 17.217 (agents),
         19.445 (laptop dips), 19.827 (looks, one per beat), 23.478 (claim), 26.609 (end card), 30.0.
LOOK:    Ground: an open sky (WebGL, rendered at 960 x 540, scaled 2x): bright blue, paler to the right,
         crossed by soft white blades of light that drift slowly. No other background.
         Hero object: the laptop picture from the website (assets/ui/laptop.webp); its screen is a light
         desktop whose wallpaper follows the hour (dawn, noon, afternoon, dusk, evening) with a light
         taskbar whose clock matches. The island hangs from the top of that screen.
         Camera (from filming-software): shots alternate close / wide / close, cut hard on the beat, and
         glide at constant speed inside each shot. Close 1.4-1.7x on the island, wide 0.86x on the laptop,
         a pull-back on the drop for the name, the looks alternate 1.32x / 1.46x per beat, a pull-out to the
         whole laptop for the claim, then the laptop sinks for the end card. Words sit outside the camera.
         The hours roll up digit by digit like a clock; the click answers with a ring.
         Ink: navy #0a2a4f for every word, #15426f for the one line under a title.
         Display: Anybody 700, width 118%. Body: Rethink Sans 600.
OBJECTS: the island (open: music, focus timer, Claude's question, copy, low battery, timers, agents;
         closed: the black pill); the pointer (Windows arrow, 64 px, white with black edge);
         the Skerry mark (white rounded square, black pill, black rock).
MOTION:  Container morph between island states: 18 frames, power3.inOut, the black shape changes
         size first and the new picture fades in over its last 8 frames.
         Hour digits: hard cut on the beat, no fade.
         Titles: slide up 24 px + fade over 14 frames, power3.out; never move after landing.
         Pointer: 22 frames, power2.inOut, arrives 4 frames before its click.
         Looks: hard cut on each beat; 3% scale settle over 10 frames, power2.out.
SHOTS:   (one lowercase sentence is typed above the laptop with a caret, after palletism; the name is
          written inside the island, after WinFloat)
  0.000-1.967   close: island plays music.            "your music,"
  1.967-3.934   wide: laptop, focus timer.            "your focus,"
  3.934-5.902   close: Claude's question, click.      "your agents,"
  5.902-7.869   medium: copying, then copied.         "your copies,"
  7.869-9.836   close: low battery.                   "your battery,"
  9.836-13.770  on the drop the island opens wide and writes "Skerry" / "A Dynamic Island for Windows"
                inside itself, then folds to its pill. "one island for all of it."
  13.770-16.229 close: four timers, one per beat.     "four timers at once."
  16.229-18.33  medium: two agents.                   "every agent, live."
  18.33-22.131  the laptop dips away; a tilted wall of seven look cards builds, one per beat, each
                named. "seven looks."
  22.131-25.082 the laptop rises back whole, island closed. "your desktop has an island now."
  25.082-30.000 the laptop sinks; the island lifts off and becomes the mark; "Skerry" wipes in;
                "Free and open source for Windows". Music fades from 28.2.
BANNED:  dark void with floating UI (the wallpaper is always the ground); glow, particles; purple or
         blue mesh gradients; everything fading up at once; titles drifting after landing; the logo
         docked in a corner; three cards in a row; any invented app screen (every island state is a
         real picture of the app); any person, company or character name on screen besides Claude
         as shown in the real app picture.
QA:      0.5 (hook readable), 2.2 / 4.35 / 6.5 / 8.1 (each morph mid and landed), 5.95 (click lands on
         SQLite), 10.9 (title), 14.5, 17.0, 18.3-21.9 (each look), 23.5 (claim), 27.5 and 29.9 (end card).
SOURCES: island pictures: website/img (app screenshots) and the app's own test renders; looks:
         website/img/looks; wallpaper: website/site.js shader. Songs, sessions and files are samples.
CREDITS: Music "South Waves" from Mixkit, Mixkit Stock Music Free License (no attribution required);
         excerpt edited to picture and faded. Interface sounds: Kenney (kenney.nl), CC0.
