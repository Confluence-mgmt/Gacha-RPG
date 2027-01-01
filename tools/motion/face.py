"""A second measure for the size of a head, beside the hair of lineup.py: the face of the still is laid over a drawing in many sizes and turns, and the best fit is named.
  run.sh face.py still.png x0,y0,x1,y1 drawing.png ...     the box is the face with the hair round it, in the still (u02: 108,134,146,166)
Read the likeness first. From .9 on the size can be trusted; below that the face is turned, has other eyes or is not to be seen, and only the eye decides."""
import sys
from multiprocessing import Pool
import cv2
import numpy as np

BIG = 3
def read(file):
    a = cv2.imread(str(file), cv2.IMREAD_UNCHANGED).astype('f4'); k = a[..., 3:] / 255
    return cv2.resize(a[..., :3] * k + np.float32([60, 110, 40]) * (1 - k), None, fx=BIG, fy=BIG, interpolation=cv2.INTER_NEAREST)


def fit(face, drawing):
    """First in large steps, then in small ones round the best: two sizes beside each other are often nearly as good."""
    _, size, turn = search(face, drawing, np.arange(.86, 1.141, .02), range(-32, 37, 4))
    return search(face, drawing, np.arange(size - .05, size + .055, .01), range(turn - 3, turn + 4))


def search(face, drawing, sizes, turns):
    """(likeness, size, turn). Turn: degrees, plus lifts the chin of a face that looks to the left."""
    best = (-1., 1., 0)
    for size in sizes:
        for turn in turns:
            q = cv2.resize(face, None, fx=size, fy=size, interpolation=cv2.INTER_AREA) if abs(size - 1) > 1e-6 else face
            h, w = q.shape[:2]; q = cv2.warpAffine(q, cv2.getRotationMatrix2D((w / 2, h / 2), -turn, 1), (w, h), borderMode=cv2.BORDER_REPLICATE)
            q = q[h // 8:h - h // 8, w // 8:w - w // 8]
            best = max(best, (float(cv2.matchTemplate(drawing, q, cv2.TM_CCOEFF_NORMED).max()), round(float(size), 2), turn))
    return best


def one(a):
    cv2.setNumThreads(1); still, (x0, y0, x1, y1), file = a
    return file, fit(read(still)[y0 * BIG:y1 * BIG, x0 * BIG:x1 * BIG], read(file))


if __name__ == '__main__':
    box = tuple(map(int, sys.argv[2].split(',')))
    with Pool(4) as p:
        for file, (like, size, turn) in p.imap(one, [(sys.argv[1], box, f) for f in sys.argv[3:]]): print(f'{file} likeness {like:.2f} size {size:.2f} turned {turn}', flush=True)
