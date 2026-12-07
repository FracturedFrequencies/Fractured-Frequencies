"""
Generates a tileable, soft cloud-shadow texture used as the sun's light cookie.
White = sunlit, grey = under a cloud. Usage: python gen_cloud_cookie.py <project root>
"""
import os
import sys

import numpy as np
from PIL import Image

S = 512
rng = np.random.default_rng(7)
Y, X = np.mgrid[0:S, 0:S].astype(np.float32)
U, V = X / S, Y / S


def value(f):
    lat = rng.random((f, f)).astype(np.float32)
    x, y = U * f, V * f
    xi, yi = np.floor(x).astype(int), np.floor(y).astype(int)
    xf, yf = x - xi, y - yi
    ux, uy = xf * xf * (3 - 2 * xf), yf * yf * (3 - 2 * yf)
    a = lat[yi % f, xi % f]; b = lat[yi % f, (xi + 1) % f]
    c = lat[(yi + 1) % f, xi % f]; d = lat[(yi + 1) % f, (xi + 1) % f]
    return (a + (b - a) * ux) * (1 - uy) + (c + (d - c) * ux) * uy


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


n = value(3) * 0.5 + value(6) * 0.27 + value(12) * 0.15 + value(24) * 0.08
cloud = smoothstep(0.50, 0.66, n)                 # 1 inside a cloud
light = 1.0 - cloud * 0.55                        # cloud shadow keeps 45 % of the sunlight
img = (np.clip(light, 0, 1) * 255 + 0.5).astype(np.uint8)
img = np.stack([img] * 3, axis=-1)

out = os.path.join(sys.argv[1], "Assets", "Art", "Textures", "Lighting")
os.makedirs(out, exist_ok=True)
Image.fromarray(img).save(os.path.join(out, "CloudShadows.png"))
print("wrote CloudShadows.png, cloud cover %.0f%%" % (cloud.mean() * 100))
