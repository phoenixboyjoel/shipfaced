"""Sea-space dressing. Clouds are authored about 1 m across, flat underneath, sitting on z = 0; the game scales them
up to hundreds of metres and hangs them 2 km away. They are drawn unlit, so their shading is painted on: white on
top, paler blue on the sides, blue-grey underneath."""

import random

from sf_kit import shapes


def cloud(seed):
    def build():
        root = shapes.root("cloud_%d" % seed, "shipfaced.sky.cloud.%d" % seed)
        rng = random.Random(seed)
        p = shapes.Part("Body", seed=seed, wonk_deg=6.0)
        puffs = 4 + seed % 2
        for i in range(puffs):
            t = (i + 0.5) / puffs
            x = -0.3 + 0.6 * t + rng.uniform(-0.03, 0.03)
            r = 0.13 + 0.09 * (1.0 - abs(t - 0.5) * 2.0) + rng.uniform(0.0, 0.03)
            p.ico((r * 1.15, r * 0.95, r * 0.9), at=(x, rng.uniform(-0.04, 0.04), r * 0.38), swatch="cloud", detail=1)
        p.cut_below(0.0, "cloud_shade")
        p.shade_by_up("cloud", "cloud_mid", "cloud_shade")
        p.finish(root)
        return root
    return build


CLOUD = dict(budget=700, size=(1.0, 0.5, 0.45), centre="base", centre_slack=0.06, parts=["Body"])
