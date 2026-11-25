"""Sea-space dressing. Clouds are authored about 1 m across, flat underneath, sitting on z = 0; the game scales them
up to hundreds of metres and hangs them 2 km away."""

import random

from sf_kit import shapes


def cloud(seed):
    def build():
        root = shapes.root("cloud_%d" % seed, "shipfaced.sky.cloud.%d" % seed)
        rng = random.Random(seed)
        p = shapes.Part("Body", seed=seed, wonk_deg=1.5)
        p.box((0.84, 0.3, 0.06), at=(0, 0, 0.03), swatch="cloud_shade", taper=0.85)
        puffs = 4 + seed % 2
        for i in range(puffs):
            t = (i + 0.5) / puffs
            x = -0.36 + 0.72 * t + rng.uniform(-0.03, 0.03)
            r = 0.1 + 0.07 * (1.0 - abs(t - 0.5) * 2.0) + rng.uniform(0.0, 0.03)
            p.ico((r, r * 0.9, r * 0.85), at=(x, rng.uniform(-0.03, 0.03), 0.06 + r * 0.6), swatch="cloud", detail=1)
        p.finish(root)
        return root
    return build


CLOUD = dict(budget=600, size=(1.0, 0.5, 0.45), centre="base", centre_slack=0.06, parts=["Body"])
