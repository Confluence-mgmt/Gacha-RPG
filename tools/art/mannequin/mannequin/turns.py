"""Turning things in space: small, exact, nothing but NumPy. Angles come in degrees."""
import numpy as np


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def cross(a, b):
    """For two single directions, five times as fast as np.cross."""
    return np.array([a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]])


def about(axis, degrees):
    x, y, z = unit(axis)
    a = np.radians(degrees)
    k = np.array([[0, -z, y], [z, 0, -x], [-y, x, 0]])
    return np.eye(3) + np.sin(a) * k + (1 - np.cos(a)) * k @ k


def vector(turn):
    """The axis times the angle in degrees."""
    angle = np.arccos(np.clip((np.trace(turn) - 1) / 2, -1, 1))
    if angle < 1e-9:
        return np.zeros(3)
    axis = np.array([turn[2, 1] - turn[1, 2], turn[0, 2] - turn[2, 0], turn[1, 0] - turn[0, 1]])
    if np.linalg.norm(axis) < 1e-9:  # half a turn
        axis = np.linalg.eigh(turn)[1][:, 2]
    return unit(axis) * np.degrees(angle)


def part(turn, share):
    v = vector(turn)
    size = np.linalg.norm(v)
    return np.eye(3) if size < 1e-9 else about(v, size * share)


def body_turn(turn=0, lean=0, side=0):
    """turn: her front goes to her left. lean: forward. side: the top goes to her left."""
    return about([0, 1, 0], turn) @ about([1, 0, 0], lean) @ about([0, 0, 1], -side)


def frame(first, second):
    """Three directions at right angles as columns: the first exactly, the second as near as it can be."""
    a = unit(first)
    b = unit(np.asarray(second) - a * (np.asarray(second) @ a))
    return np.stack([a, b, cross(a, b)], 1)


def between(a, b):
    return float(np.degrees(np.arccos(np.clip(unit(a) @ unit(b), -1, 1))))


def turned_about(axis, start, end):
    """How far one goes around the axis from start to end, with sign."""
    axis = unit(axis)
    a = np.asarray(start) - axis * (np.asarray(start) @ axis)
    b = np.asarray(end) - axis * (np.asarray(end) @ axis)
    return float(np.degrees(np.arctan2(cross(a, b) @ axis, a @ b)))


def swing(a, b):
    """The shortest turn from one direction to another."""
    a, b = unit(a), unit(b)
    c = cross(a, b)
    if np.linalg.norm(c) < 1e-9:
        return np.eye(3) if a @ b > 0 else about(cross(a, [.3, .5, .8]), 180)
    return about(c, between(a, b))


def skin(points, weights, turns, moves):
    """Dual quaternions, so that a bent elbow and a turned forearm keep their volume (Kavan and others, 2007)."""
    quats = np.array([_quaternion(t) for t in turns])
    quats *= np.where(quats @ quats[0] < 0, -1, 1)[:, None]
    dual = .5 * _times(np.concatenate([np.zeros((len(moves), 1)), moves], 1), quats)
    main = np.argmax(weights, 1)
    sign = np.where(np.einsum("ij,kj->ik", quats[main], quats) < 0, -1, 1)
    real, other = (weights * sign) @ quats, (weights * sign) @ dual
    size = np.linalg.norm(real, axis=1, keepdims=True)
    real, other = real / size, other / size
    w, v = real[:, :1], real[:, 1:]
    out = points + 2 * np.cross(v, np.cross(v, points) + w * points)
    return out + 2 * (w * other[:, 1:] - other[:, :1] * v + np.cross(v, other[:, 1:]))


def _quaternion(m):
    v = vector(m)
    half = np.radians(np.linalg.norm(v)) / 2
    return np.concatenate([[np.cos(half)], unit(v) * np.sin(half) if half > 1e-9 else np.zeros(3)])


def _times(a, b):
    w = a[:, 0] * b[:, 0] - (a[:, 1:] * b[:, 1:]).sum(1)
    v = a[:, :1] * b[:, 1:] + b[:, :1] * a[:, 1:] + np.cross(a[:, 1:], b[:, 1:])
    return np.concatenate([w[:, None], v], 1)
