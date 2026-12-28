"""The camera of a pose: where it stands, and where a point falls in the picture (0 to 1, from the top left corner)."""
import numpy as np

from .turns import about


class Camera:
    def __init__(self, told, size=(2048, 2048)):
        self.told, self.size = told, size
        self.lens, self.wide = told.get("lens", 85), told["wide"]
        # below: the camera stands lower and looks up. roll: the picture tilts, her head goes to the right of the picture.
        turn = about([0, 1, 0], told.get("turn", 0)) @ about([1, 0, 0], told.get("below", 0)) @ about([0, 0, 1], told.get("roll", 0))
        self.right, self.up, self.back = turn.T
        self.look = np.array(told["look"], float)
        self.far = self.lens / 36 * self.wide
        self.place = self.look + self.back * self.far

    def seen(self, points):
        """x and y in the picture, and the distance from the lens."""
        p = np.atleast_2d(np.asarray(points, float)) - self.place
        far = -(p @ self.back)
        zoom = self.lens / 36
        high = self.size[1] / self.size[0]
        return np.stack([.5 + p @ self.right / far * zoom, .5 - p @ self.up / far * zoom / high, far], 1)

    def scene(self):
        return {"right": self.right.tolist(), "up": self.up.tolist(), "back": self.back.tolist(),
                "place": self.place.tolist(), "lens": self.lens}


def lamp(told):
    """Where the main light of a pose comes from: to the right, up, and toward us, as seen in the picture."""
    return np.array(told.get("light", {}).get("from", [-.85, .6, 1.2]), float)
