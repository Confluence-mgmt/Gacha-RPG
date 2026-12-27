"""Size guide for the painting of u04: the front gauntlet of key_u04c cut out, made smaller and set back on the arm.

usage: smaller_fist_painting.py <key_u04c/level-0-1/generated.png> <out.png>
"""
import sys

import cv2
import numpy as np

SCALE, HOLD = .66, (640, 985)  # HOLD: the middle of the rear bronze band, which stays in its place
pic = cv2.imread(sys.argv[1])
outline = np.array([(40, 890), (110, 850), (190, 838), (330, 852), (480, 858), (590, 860), (640, 975), (610, 1075), (500, 1118), (330, 1130), (270, 1180), (190, 1172), (60, 1105), (40, 1000)], np.int32)
mask = np.zeros(pic.shape[:2], np.uint8); cv2.fillPoly(mask, [outline], 255)
bare = pic.copy(); wide = cv2.dilate(mask, np.ones((25, 25), np.uint8))
wide[:, 640:] = 0
ground = pic[700:780, 60:400].reshape(-1, 3).mean(0); bare[wide > 0] = ground
move = np.float32([[SCALE, 0, HOLD[0] * (1 - SCALE)], [0, SCALE, HOLD[1] * (1 - SCALE)]])
size = pic.shape[1], pic.shape[0]
small, cut = cv2.warpAffine(pic, move, size, flags=cv2.INTER_AREA), cv2.warpAffine(mask, move, size)
part = (cut / 255.)[..., None]
cv2.imwrite(sys.argv[2], (bare * (1 - part) + small * part).astype(np.uint8))
