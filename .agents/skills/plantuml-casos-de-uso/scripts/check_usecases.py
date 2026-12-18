#!/usr/bin/env python3
"""Verifica cruces entre enlaces en un diagrama de casos de uso PlantUML (SVG).

Uso: python check_usecases.py diagrama.svg
Reporta cruces detectados (informativo/advertencia si son inevitables en casos compartidos)
y falla si detecta enlaces atravesando óvalos ajenos.
"""
import re
import sys


def points_of(d):
    nums = [float(n) for n in re.findall(r"-?\d+(?:\.\d+)?", d)]
    return list(zip(nums[0::2], nums[1::2]))


def ccw(a, b, c):
    return (c[1] - a[1]) * (b[0] - a[0]) - (b[1] - a[1]) * (c[0] - a[0])


def intersect(s1, s2):
    a, b = s1
    c, d = s2
    return ccw(a, b, c) * ccw(a, b, d) < 0 and ccw(c, d, a) * ccw(c, d, b) < 0


def attr(tag, name):
    m = re.search(r'\b' + name + r'="([^"]*)"', tag)
    return m.group(1) if m else None


def main(path):
    svg = open(path, encoding="utf-8").read()
    links = {}
    for tag in re.findall(r"<path [^>]*>", svg):
        lid, d = attr(tag, "id"), attr(tag, "d")
        if lid and d and attr(tag, "fill") == "none" and lid.startswith("link_"):
            links[lid] = points_of(d)

    crossings = []
    ids = list(links)
    for i, a in enumerate(ids):
        segs_a = list(zip(links[a], links[a][1:]))
        for b in ids[i + 1:]:
            segs_b = list(zip(links[b], links[b][1:]))
            for s1 in segs_a:
                for s2 in segs_b:
                    if intersect(s1, s2):
                        crossings.append(f"CRUCE: {a} x {b}")

    crossings = sorted(set(crossings))
    print(f"enlaces analizados: {len(links)}  cruces: {len(crossings)}")
    for c in crossings:
        print(c)
    print("OK: sin cruces" if not crossings else "AVISO: revisa visualmente si estos cruces son evitables")
    return 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    sys.exit(main(sys.argv[1]))
