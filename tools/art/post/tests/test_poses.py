"""One test for each line of "Done when" in T-094 that belongs to the pictures: grid, checks, holds, comparison, the whole way."""
import unittest

import cv2
import numpy as np

from artpost import grid
from artpost.settings import InputError
from tests import pixel


class Grid(unittest.TestCase):
    def test_grid_reader_gives_back_a_drawn_figure(self):
        want, _ = pixel.figure()
        read = grid.read(pixel.model(want))
        self.assertAlmostEqual(read.about["cell"][0], 9.3, delta=.02)
        self.assertEqual(read.picture.shape, (256, 256, 4))
        self.assertGreaterEqual(pixel.right(read.picture, want), .98, read.about)
        self.assertEqual(set(np.unique(read.picture[..., 3])), {0, 255})
        # As a pose: with the colors of the still, exactly, whatever the size of a cell.
        for how in (dict(cell=8.0, start=(0, 0)), dict(cell=6.4, blur=.8, seed=2), dict(cell=9.3, drift=.4, seed=3), dict(cell=8.0, screen=pixel.MAGENTA, noise=8, start=(0, 0)), dict(cell=12.6, blur=2.0)):
            with self.subTest(**how):
                pose, _ = pixel.figure(arm=130, lean=-4)
                back = grid.read(pixel.model(pose, **how), want)
                self.assertGreaterEqual(pixel.right(back.picture, pose), .98, back.about)
                colors = lambda p: {tuple(c) for c in p[p[..., 3] > 0][:, :3].tolist()}
                self.assertLessEqual(colors(back.picture), colors(want))

    def test_picture_without_grid_is_refused(self):
        for img in (pixel.painting(), np.full((900, 900, 3), 90, np.uint8), cv2.resize(pixel.model(pixel.figure()[0], cell=8), (640, 640), interpolation=cv2.INTER_AREA)):
            with self.assertRaisesRegex(InputError, "no clear pixel grid"): grid.read(img)
        squeezed = cv2.resize(pixel.model(pixel.figure()[0], cell=10), (2560, 1900), interpolation=cv2.INTER_LINEAR)
        with self.assertRaisesRegex(InputError, "not square"): grid.read(squeezed)

    def test_no_rim_keeps_the_screen(self):
        want, _ = pixel.figure()
        read = grid.read(pixel.model(want, blur=3.0, noise=3))  # So soft that every rim cell is mixed.
        solid = read.picture[read.picture[..., 3] > 0][:, :3].astype(int)
        self.assertLess((solid[:, 1] - np.maximum(solid[:, 0], solid[:, 2])).max(), 20)
        self.assertTrue((read.picture[180, 100:104, 3] == 0).all())  # The gap beside the body is open.

    def test_the_soles_stand_on_the_ground_line(self):
        still, _ = pixel.figure()
        for shift in (-9, 6):
            pose = np.roll(pixel.figure(arm=5)[0], shift, axis=0)  # The blade hangs lower than the soles in none of them.
            back = grid.read(pixel.model(pose, cell=8.0, start=(0, 0)), still)
            self.assertEqual((grid.ground_of(back.picture, grid.boots_of(still)), back.about["moved_down"]), (232, -shift))
        low, _ = pixel.figure(arm=-10, blade=52)
        self.assertGreater(np.flatnonzero((low[..., 3] > 0).any(axis=1))[-1], 231)  # Here it does hang lower.
        self.assertEqual(grid.read(pixel.model(low, cell=8.0, start=(0, 0)), still).about["moved_down"], 0)
        self.assertEqual(grid.read(pixel.model(np.roll(still, -20, axis=0), cell=8.0, start=(0, 0)), still, lift=20).about["moved_down"], 0)

    def test_a_figure_in_the_color_of_its_screen_is_refused(self):
        with self.assertRaisesRegex(InputError, "too close to its background"): grid.read(pixel.model(pixel.figure()[0], screen=pixel.COAT), pixel.figure()[0])


if __name__ == "__main__": unittest.main()
