import sys, os
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'scripts'))
from er_drawio import ER

er = ER("Tienda - ER", "0.1")
er.ent('Cliente', 0, 0, 160, 300); er.ent('Orden', 400, 20); er.ent('Pago', 400, 140)
er.ent('Orden_Linea', 400, 260); er.ent('Producto', 800, 260)
er.hor('realiza', 'Cliente', 'Orden', 50, '1', '0..N')
er.hor('liquida', 'Cliente', 'Pago', 170, '1', '0..N')
er.hor('contiene', 'Cliente', 'Orden_Linea', 290, '1', '0..N')   # ejemplo ilustrativo
er.hor('vende', 'Orden_Linea', 'Producto', 290, '0..N', '1')
problemas = er.validar()
print('\n'.join(problemas) or 'sin problemas')
er.guardar('ejemplo-er-v0.1.drawio'); er.vista_previa('ejemplo-prev.png')
