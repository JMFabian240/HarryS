#!/usr/bin/env python3
"""Verifica que un diagrama de máquina de estados PlantUML (SVG) no tenga diagonales ni cruces.

Uso: python check_state_ortho.py diagrama.svg
Código de salida: 0 = ortogonal (0 diagonales, 0 cruces), 1 = hay diagonales, cruces o 0 transiciones.
"""
import re
import sys

TOL = 2.0  # tolerancia en px para segmentos horizontales/verticales


def parse_svg_path_segments(d):
    """Extrae segmentos rectos reales incluso cuando Graphviz ortho emite C colineales."""
    tokens = re.findall(r"[MLHVQCSTAZmlhvqcstaz]|-?\d+(?:\.\d+)?", d)
    segs = []
    cmd = None
    i = 0
    cx = cy = 0.0
    while i < len(tokens):
        t = tokens[i]
        if t.isalpha():
            cmd = t
            i += 1
            continue
        if cmd == "M":
            cx, cy = float(tokens[i]), float(tokens[i + 1])
            i += 2
            cmd = "L"
        elif cmd == "L":
            nx, ny = float(tokens[i]), float(tokens[i + 1])
            segs.append(((cx, cy), (nx, ny)))
            cx, cy = nx, ny
            i += 2
        elif cmd == "H":
            nx = float(tokens[i])
            segs.append(((cx, cy), (nx, cy)))
            cx = nx
            i += 1
        elif cmd == "V":
            ny = float(tokens[i])
            segs.append(((cx, cy), (cx, ny)))
            cy = ny
            i += 1
        elif cmd == "C":
            x1, y1, x2, y2, nx, ny = map(float, tokens[i:i + 6])
            # Solo validar como segmento recto si los puntos de control son colineales en eje X o Y
            if abs(cx - nx) <= TOL and abs(x1 - cx) <= TOL and abs(x2 - cx) <= TOL:
                segs.append(((cx, cy), (nx, ny)))
            elif abs(cy - ny) <= TOL and abs(y1 - cy) <= TOL and abs(y2 - cy) <= TOL:
                segs.append(((cx, cy), (nx, ny)))
            else:
                segs.append(((cx, cy), (nx, ny)))
            cx, cy = nx, ny
            i += 6
        else:
            i += 1
    return [(p, q) for p, q in segs if abs(p[0] - q[0]) > 0.5 or abs(p[1] - q[1]) > 0.5]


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
        if lid and d and attr(tag, "fill") == "none" and ("-to-" in lid or "-backto-" in lid or lid.startswith("link_")):
            links[lid] = parse_svg_path_segments(d)

    if not links:
        print("FALLO: 0 transiciones detectadas en el SVG")
        return 1

    problems = []
    for lid, segs in links.items():
        for p, q in segs:
            dx, dy = abs(p[0] - q[0]), abs(p[1] - q[1])
            if dx > TOL and dy > TOL:
                problems.append(f"DIAGONAL: {lid} segmento {p} -> {q}")

    ids = list(links)
    for i, a in enumerate(ids):
        for b in ids[i + 1:]:
            for s1 in links[a]:
                for s2 in links[b]:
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
