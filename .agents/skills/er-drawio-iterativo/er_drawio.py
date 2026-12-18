#!/usr/bin/env python3
"""Generador y validador de ER (notacion Chen) para draw.io.
Entidades azules, relaciones verdes, solo lineas rectas o a 90 grados.
Uso: ver ejemplos/ejemplo_spec.py   ->   python3 ejemplos/ejemplo_spec.py
"""
from xml.sax.saxutils import quoteattr
import xml.dom.minidom

AZUL = ('#dae8fc', '#1f5fa8'); VERDE = ('#d5e8d4', '#2d7a2d')
DW, DH = 120, 56  # tamano del rombo

class ER:
    def __init__(self, titulo='ER', version='0.1'):
        self.titulo, self.version = titulo, version
        self.E = {}   # clave -> (x, y, w, h, nombre)
        self.R = []   # (nombre, a, b, puntos, card_a, card_b, tramo_rombo, t)

    def ent(self, k, x, y, w=160, h=60, nombre=None):
        self.E[k] = (x, y, w, h, nombre or k)

    def punto(self, k, fx, fy):
        x, y, w, h, _ = self.E[k]; return (x + w * fx, y + h * fy)

    def rel(self, nombre, a, pa, b, pb, ca, cb, via=(), tramo=None, t=.5):
        """pa/pb: puntos en el borde; via: puntos de paso ortogonales;
        tramo: indice del segmento donde va el rombo (por defecto el mas largo)."""
        self.R.append((nombre, a, b, [pa, *via, pb], ca, cb, tramo, t))

    def hor(self, nombre, a, b, y, ca, cb):
        A, B = self.E[a], self.E[b]; izq = A[0] < B[0]
        self.rel(nombre, a, (A[0] + A[2] if izq else A[0], y), b, (B[0] if izq else B[0] + B[2], y), ca, cb)

    def ver(self, nombre, a, b, x, ca, cb):
        A, B = self.E[a], self.E[b]; abajo = A[1] < B[1]
        self.rel(nombre, a, (x, A[1] + A[3] if abajo else A[1]), b, (x, B[1] if abajo else B[1] + B[3]), ca, cb)

    # ---------- geometria
    def _rombos(self):
        out = []
        for n, a, b, pts, ca, cb, seg, t in self.R:
            L = [((q[0]-p[0])**2 + (q[1]-p[1])**2) ** .5 for p, q in zip(pts, pts[1:])]
            i = seg if seg is not None else L.index(max(L))
            p, q = pts[i], pts[i+1]
            m = (p[0] + (q[0]-p[0]) * t, p[1] + (q[1]-p[1]) * t)
            out.append((m, pts[:i+1] + [m], [m] + pts[i+1:]))
        return out

    @staticmethod
    def _toca(s, c):
        (a, b) = s; ax0, ax1 = sorted((a[0], b[0])); ay0, ay1 = sorted((a[1], b[1]))
        (p, q) = c; px0, px1 = sorted((p[0], q[0])); py0, py1 = sorted((p[1], q[1]))
        return ax0 <= px1 and px0 <= ax1 and ay0 <= py1 and py0 <= ay1

    def validar(self):
        """Devuelve la lista de problemas; vacia = diagrama limpio."""
        err, D, segs = [], self._rombos(), []
        for n, (nom, a, b, pts, *_ ) in enumerate(self.R):
            for p, q in zip(pts, pts[1:]):
                if abs(p[0]-q[0]) > .1 and abs(p[1]-q[1]) > .1: err.append(f'DIAGONAL {nom} {p}->{q}')
                segs.append((n, p, q))
            for k, p in ((a, pts[0]), (b, pts[-1])):
                x, y, w, h, _ = self.E[k]
                if not (x-1 <= p[0] <= x+w+1 and y-1 <= p[1] <= y+h+1): err.append(f'SUELTA {nom} no toca {k}')
        for i, (n, p, q) in enumerate(segs):
            for m, c, d in segs[i+1:]:
                if m != n and self._toca((p, q), (c, d)): err.append(f'CRUCE {self.R[n][0]} / {self.R[m][0]}')
        cajas = [(k, v[0], v[1], v[2], v[3]) for k, v in self.E.items()]
        cajas += [(f'<{self.R[i][0]}>', m[0]-DW/2, m[1]-DH/2, DW, DH) for i, (m, _, _) in enumerate(D)]
        for i, (k, x, y, w, h) in enumerate(cajas):
            for k2, x2, y2, w2, h2 in cajas[i+1:]:
                if x < x2+w2 and x2 < x+w and y < y2+h2 and y2 < y+h: err.append(f'ENCIMA {k} {k2}')
            for n, p, q in segs:
                if k in (self.R[n][1], self.R[n][2], f'<{self.R[n][0]}>'): continue
                if self._toca((p, q), ((x+1, y+1), (x+w-1, y+h-1))): err.append(f'ATRAVIESA {self.R[n][0]} {k}')
        return err

    # ---------- salida
    def guardar(self, ruta, titulo_xy=(0, -120)):
        C, ids, D = [], {k: f'e{i}' for i, k in enumerate(self.E)}, self._rombos()
        def v(i, val, st, x, y, w, h):
            C.append(f'<mxCell id="{i}" value={quoteattr(val)} style="{st}" vertex="1" parent="1"><mxGeometry x="{x:.0f}" y="{y:.0f}" width="{w:.0f}" height="{h:.0f}" as="geometry"/></mxCell>')
        for k, (x, y, w, h, nm) in self.E.items():
            v(ids[k], nm, f'rounded=0;whiteSpace=wrap;html=1;fillColor={AZUL[0]};strokeColor={AZUL[1]};fontStyle=1;fontSize=12;', x, y, w, h)
        def frac(k, p):
            x, y, w, h, _ = self.E[k]; return (p[0]-x)/w, (p[1]-y)/h
        def lado(m, p):
            dx, dy = p[0]-m[0], p[1]-m[1]
            return ((1 if dx > 0 else 0), .5) if abs(dx) > abs(dy) else (.5, (1 if dy > 0 else 0))
        def arista(i, s, t, ex, en, via, card, pos):
            st = ('edgeStyle=orthogonalEdgeStyle;rounded=0;html=1;endArrow=none;startArrow=none;strokeColor=#333333;'
                  f'exitX={ex[0]:.4f};exitY={ex[1]:.4f};exitDx=0;exitDy=0;entryX={en[0]:.4f};entryY={en[1]:.4f};entryDx=0;entryDy=0;')
            w = ''.join(f'<mxPoint x="{a:.0f}" y="{b:.0f}"/>' for a, b in via)
            w = f'<Array as="points">{w}</Array>' if w else ''
            C.append(f'<mxCell id="{i}" style="{st}" edge="1" parent="1" source="{s}" target="{t}"><mxGeometry relative="1" as="geometry">{w}</mxGeometry></mxCell>')
            C.append(f'<mxCell id="{i}c" value="{card}" style="edgeLabel;html=1;fontSize=11;fontStyle=1;labelBackgroundColor=#ffffff;" vertex="1" connectable="0" parent="{i}"><mxGeometry x="{pos}" relative="1" as="geometry"><mxPoint as="offset"/></mxGeometry></mxCell>')
        for n, ((nom, a, b, pts, ca, cb, _, _), (m, h1, h2)) in enumerate(zip(self.R, D)):
            v(f'r{n}', nom, f'rhombus;whiteSpace=wrap;html=1;fillColor={VERDE[0]};strokeColor={VERDE[1]};fontSize=10;', m[0]-DW/2, m[1]-DH/2, DW, DH)
            arista(f'a{n}', ids[a], f'r{n}', frac(a, h1[0]), lado(m, h1[-2]), h1[1:-1], ca, -0.6)
            arista(f'b{n}', f'r{n}', ids[b], lado(m, h2[1]), frac(b, h2[-1]), h2[1:-1], cb, 0.6)
        v('t', f"<b style=\"font-size:20px\">{self.titulo}</b><br>Version {self.version}", 'text;html=1;align=left;verticalAlign=middle;', *titulo_xy, 520, 60)
        xml = ('<mxfile><diagram id="er" name="ER v%s"><mxGraphModel grid="1" gridSize="10" page="0"><root>'
               '<mxCell id="0"/><mxCell id="1" parent="0"/>%s</root></mxGraphModel></diagram></mxfile>') % (self.version, ''.join(C))
        open(ruta, 'w').write(xml); xml_ok = xml_dom = xml  # noqa
        xml_dom = xml; import xml.dom.minidom as md; md.parseString(xml)
        return ruta

    def vista_previa(self, ruta='prev.png', margen=200):
        from PIL import Image, ImageDraw, ImageFont
        xs = [v[0] for v in self.E.values()] + [v[0]+v[2] for v in self.E.values()]
        ys = [v[1] for v in self.E.values()] + [v[1]+v[3] for v in self.E.values()]
        X, Y = margen - min(xs), margen - min(ys)
        im = Image.new('RGB', (int(max(xs)-min(xs)+2*margen), int(max(ys)-min(ys)+2*margen)), 'white')
        g, f = ImageDraw.Draw(im), ImageFont.load_default(size=13)
        for _, _, _, pts, ca, cb, _, _ in self.R:
            P = [(a+X, b+Y) for a, b in pts]; g.line(P, fill='#333', width=2)
            for p, q, c in ((P[0], P[1], ca), (P[-1], P[-2], cb)):
                d = max(((q[0]-p[0])**2 + (q[1]-p[1])**2) ** .5, 1)
                g.text((p[0]+(q[0]-p[0])/d*22, p[1]+(q[1]-p[1])/d*22), c, fill='black', font=f, anchor='mm')
        for x, y, w, h, nm in self.E.values():
            g.rectangle([x+X, y+Y, x+X+w, y+Y+h], fill=AZUL[0], outline=AZUL[1], width=2); g.text((x+X+w/2, y+Y+h/2), nm, fill='black', font=f, anchor='mm')
        for (nom, *_), (m, _, _) in zip(self.R, self._rombos()):
            cx, cy = m[0]+X, m[1]+Y
            g.polygon([(cx-60, cy), (cx, cy-28), (cx+60, cy), (cx, cy+28)], fill=VERDE[0], outline=VERDE[1]); g.text((cx, cy), nom, fill='black', font=f, anchor='mm')
        im.save(ruta); return ruta
