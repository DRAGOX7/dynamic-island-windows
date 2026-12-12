"""Turns what laptop.py rendered into the files the website uses.   python pack.py <render folder>

img/laptop.webp        the laptop
img/laptop-light.webp  the light its screen throws, as transparency, so that CSS can colour it like the wallpaper
laptop.js              the KEYS line: where each key is, in hundredths of a percent of the picture"""
import json, pathlib, re, sys
from PIL import Image

src, site = pathlib.Path(sys.argv[1]), pathlib.Path(__file__).resolve().parent.parent
j = json.load(open(src / 'laptop.json'))
body = Image.open(src / 'body.png').convert('RGBA'); W, H = body.size
body.save(site / 'img/laptop.webp', quality=90, alpha_quality=100, method=6)

light = Image.new('RGBA', (W, H), (0, 0, 0, 255)); light.alpha_composite(Image.open(src / 'glow.png').convert('RGBA'))
level = light.convert('L'); s = j['screen']
level.paste(0, (0, 0, W, round(s[3] * H) + 3))  # the screen itself is the page's
level = level.resize((W // 2, H // 2), Image.LANCZOS); out = Image.new('RGBA', level.size, (255, 255, 255, 255)); out.putalpha(level)
out.save(site / 'img/laptop-light.webp', quality=60, alpha_quality=80, method=6)

keys = {k: ' '.join(f'{round(x * 10000)},{round(y * 10000 * H / W)}' for x, y in p) for k, p in j['keys'].items()}
js = site / 'laptop.js'; t = js.read_text(encoding='utf-8')
t, n = re.subn(r'const KEYS = .*;', lambda m: 'const KEYS = ' + json.dumps(keys, separators=(',', ':')) + ';', t); assert n == 1
js.write_text(t, encoding='utf-8', newline='\n')
print('picture', W, H, 'screen in parts of 100: left %.3f top %.3f width %.3f height %.3f' % (s[0] * 100, s[1] * 100, (s[2] - s[0]) * 100, (s[3] - s[1]) * 100))
for f in ('laptop.webp', 'laptop-light.webp'): print(f, (site / 'img' / f).stat().st_size // 1024, 'KB')
