#!/usr/bin/env python3
"""Verifica que un diagrama de máquina de estados PlantUML (SVG) no tenga diagonales ni cruces.

Uso: python check_state_ortho.py diagrama.svg
Código de salida: 0 = ortogonal (0 diagonales, 0 cruces), 1 = hay diagonales o cruces.
"""
import re
import sys

TOL = 1.5  # tolerancia en px para alinear ejes X o Y


def parse_svg_path_points(d):
    """Extrae vértices de comandos M/L/H/V; rechaza curvas Bézier C/Q/A si no son rectas."""
    tokens = re.findall(r"[MLHVQCZmlhvqcz]|-?\d+(?:\.\d+)?", d)
    pts = []
    cmd = None
    i = 0
    cx = cy = 0.0
    has_curve = False
    while i < len(tokens):
        t = tokens[i]
        if t.isalpha():
            cmd = t
            i += 1
            continue
        if cmd in ("M", "L"):
            cx, cy = float(tokens[i]), float(tokens[i + 1])
            pts.append((cx, cy))
            i += 2
        elif cmd == "H":
            cx = float(tokens[i])
            pts.append((cx, cy))
            i += 1
        elif cmd == "V":
            cy = float(tokens[i])
            pts.append((cx, cy))
            i += 1
        elif cmd in ("C", "Q", "S", "T"):
            has_curve = True
            nums = 6 if cmd == "C" else (4 if cmd in ("Q", "S") else 2)
            cx, cy = float(tokens[i + nums - 2]), float(tokens[i + nums - 1])
            pts.append((cx, cy))
            i += nums
        else:
            i += 1
    return pts, has_curve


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
            links[lid] = parse_svg_path_points(d)

    problems = []
    for lid, (pts, has_curve) in links.items():
        if has_curve:
            problems.append(f"CURVA/DIAGONAL: {lid} contiene segmentos curvos (usa skinparam linetype ortho)")
        for p, q in zip(pts, pts[1:]):
            dx, dy = abs(p[0] - q[0]), abs(p[1] - q[1])
            if dx > TOL and dy > TOL:
                problems.append(f"DIAGONAL: {lid} segmento {p} -> {q}")

    ids = list(links)
    for i, a in enumerate(ids):
        segs_a = list(zip(links[a][0], links[a][0][1:]))
        for b in ids[i + 1:]:
            segs_b = list(zip(links[b][0], links[b][0][1:]))
            for s1 in segs_a:
                for s2 in segs_b:
                    if intersect(s1, s2):
                        problems.append(f"CRUCE: {a} x {b}")

    print(f"transiciones analizadas: {len(links)}")
    for p in sorted(set(problems)):
        print(p)
    print("OK: ortogonal y sin cruces" if not problems else f"FALLO: {len(set(problems))} problema(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    sys.exit(main(sys.argv[1]))
