# The light round a whole hero ends softly before the edge of his picture: a light that ends in a straight line is a mistake (ruling R120).
#   python3 rim.py      goes over every figure_*.png in place. A second run changes nothing.
# frame.py calls soft() on each whole figure, so a full run gives the same. What is solid, and the last FREE pixels round it, stay as they are.
import glob, os
import cv2, numpy as np
from PIL import Image
OUT = os.path.dirname(os.path.abspath(__file__)) + '/../Resources/Looks/Plain/Pictures/'
WAY, FREE = 330, 26
def soft(im):
    a = np.asarray(im.convert('RGBA')).copy(); h, w = a.shape[:2]; al = a[..., 3].astype('f4'); y, x = np.mgrid[0:h, 0:w]
    edge = np.minimum(np.minimum(x, w - 1 - x), np.minimum(y, h - 1 - y)).astype('f4')
    solid = cv2.distanceTransform((al < 200).astype('u1'), cv2.DIST_L2, 5)  # how far from what is painted
    most = 255 * np.maximum((edge / WAY) ** 2, np.clip((FREE - solid) / FREE, 0, 1) * np.clip(edge / 12, 0, 1))
    a[..., 3] = np.where(al >= 200, al, np.minimum(al, np.floor(most))).astype('u1'); return Image.fromarray(a)
if __name__ == '__main__':
    for f in sorted(glob.glob(OUT + 'figure_*.png')):
        im = Image.open(f).convert('RGBA'); new = soft(im)
        if new.tobytes() != im.tobytes(): new.save(f, optimize=True); print(os.path.basename(f))
