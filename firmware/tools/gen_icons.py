import numpy as np, math

SS = 8   # szupermintavétel


def render(w, h, shapes):
    """shapes: list of ('arc', cx, cy, r, a0, a1, width) | ('dot', cx, cy, r) | ('line', x0, y0, x1, y1, width) - vásznon px-ben"""
    W, H = w * SS, h * SS
    ys, xs = np.mgrid[0:H, 0:W]
    px = (xs + 0.5) / SS
    py = (ys + 0.5) / SS
    mask = np.zeros((H, W), bool)
    for s in shapes:
        if s[0] == 'dot':
            _, cx, cy, r = s
            mask |= (px - cx) ** 2 + (py - cy) ** 2 <= r * r
        elif s[0] == 'arc':
            _, cx, cy, r, a0, a1, wd = s
            d = np.hypot(px - cx, py - cy)
            ang = np.degrees(np.arctan2(-(py - cy), px - cx))   # felfelé = 90 fok
            ok = (ang >= a0) & (ang <= a1)
            mask |= ok & (np.abs(d - r) <= wd / 2)
            # lekerekített végek
            for a in (a0, a1):
                ex = cx + r * math.cos(math.radians(a)); ey = cy - r * math.sin(math.radians(a))
                mask |= (px - ex) ** 2 + (py - ey) ** 2 <= (wd / 2) ** 2
        elif s[0] == 'line':
            _, x0, y0, x1, y1, wd = s
            vx, vy = x1 - x0, y1 - y0
            L2 = vx * vx + vy * vy
            t = np.clip(((px - x0) * vx + (py - y0) * vy) / L2, 0, 1)
            d = np.hypot(px - (x0 + t * vx), py - (y0 + t * vy))
            mask |= d <= wd / 2
    a = mask.reshape(h, SS, w, SS).mean(axis=(1, 3))
    return np.round(a * 255).astype(np.uint8)


# WiFi: 17x13, három ív + pont
cx, cy = 8.5, 11.6
wifi = render(17, 13, [('dot', cx, cy, 1.35)] + [('arc', cx, cy, r, 45, 135, 1.7) for r in (4.4, 7.4, 10.4)])

# Bluetooth: 11x15, a "rúna"
bt_pts = [(1.5, 4.6), (9.0, 10.4), (5.0, 14.0), (5.0, 1.0), (9.0, 4.6), (1.5, 10.4)]
bt = render(11, 15, [('line',) + bt_pts[i] + bt_pts[i + 1] + (1.7,) for i in range(len(bt_pts) - 1)])


def arr(name, a):
    flat = a.flatten().tolist()
    rows = []
    for i in range(0, len(flat), 17):
        rows.append('  ' + ', '.join('0x%02X' % v for v in flat[i:i + 17]) + ',')
    return 'static const uint8_t %s[] = {\n%s\n};\n' % (name, '\n'.join(rows))


def show(a):
    for r in a:
        print(''.join(' .:*#'[min(4, v // 52)] for v in r))
    print()


show(wifi); show(bt)

out = '''// ============================================================
// Icons.h - kis állapotjel-képek a kijelző fejlécéhez (A8 maszk, a színt a recolor adja)
// A WiFi (17x13) és a Bluetooth (11x15) jel pixelgrafika, NEM betűtípus-glifa: nem függ a betűtípus tartalmától.
// A képeket a firmware/tools/gen_icons.py generálja.
// ============================================================
#pragma once

''' + arr('ico_wifi_map', wifi) + '\n' + arr('ico_bt_map', bt) + '''
static lv_image_dsc_t ico_wifi;
static lv_image_dsc_t ico_bt;

static void icons_init() {
  ico_wifi.header.magic = LV_IMAGE_HEADER_MAGIC;
  ico_wifi.header.cf = LV_COLOR_FORMAT_A8;
  ico_wifi.header.flags = 0;
  ico_wifi.header.w = 17;
  ico_wifi.header.h = 13;
  ico_wifi.header.stride = 17;
  ico_wifi.data_size = sizeof(ico_wifi_map);
  ico_wifi.data = ico_wifi_map;

  ico_bt.header.magic = LV_IMAGE_HEADER_MAGIC;
  ico_bt.header.cf = LV_COLOR_FORMAT_A8;
  ico_bt.header.flags = 0;
  ico_bt.header.w = 11;
  ico_bt.header.h = 15;
  ico_bt.header.stride = 11;
  ico_bt.data_size = sizeof(ico_bt_map);
  ico_bt.data = ico_bt_map;
}
'''
open(r'C:\Users\ROOCK\Documents\GitHub\Pascal-Controller\firmware\src\Icons.h', 'w', encoding='utf-8', newline='\n').write(out)
print('Icons.h kész')
