<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { AlertTriangle, Link2, Plus, RefreshCw, Trash2, Upload } from 'lucide-vue-next'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import StatusTag from '@/shared/components/StatusTag.vue'
import { formatFechaHoraMx } from '@/shared/utils/datetime'
import { formatMxnFromCentavos } from '@/shared/utils/money'
import {
  actualizarCategoria,
  actualizarInsumo,
  actualizarProducto,
  crearCategoria,
  crearInsumo,
  crearProducto,
  listarAlertasStockBajo,
  listarCategoriasAdmin,
  listarInsumosAdmin,
  listarMovimientosInventario,
  listarProductosAdmin,
  listarVinculosInsumosProducto,
  reemplazarVinculosInsumosProducto,
  registrarAjusteFisico,
  registrarBajaInventario,
  registrarEntradaSurtido,
  registrarPreparacionDia,
  subirImagenProducto,
  type AlertaStockItem,
  type CategoriaAdminItem,
  type EntradaSurtidoLineaRequest,
  type InsumoAdminItem,
  type ModoConsumoInsumo,
  type MovimientoInventarioItem,
  type ProductoAdminItem,
  type ProductoInsumoVinculoItem,
  type TipoBajaInventario,
  type TipoEntradaSurtido,
  type TipoMovimientoInventario,
} from './api'
import {
  extractErrorMessage,
  formatCentavosToInput,
  parsePesosToCentavos,
  safeFormatDateTime,
} from './helpers'
import { useModalFocus } from './useModalFocus'

type InvTab = 'productos' | 'categorias' | 'insumos' | 'entradas' | 'ajustes' | 'alertas'

const MAX_IMAGE_BYTES = 3 * 1024 * 1024
const ALLOWED_IMAGE_TYPES = new Set(['image/webp', 'image/png', 'image/jpeg'])

const tabActiva = ref<InvTab>('productos')
const cargando = ref(false)
const error = ref<string | null>(null)
const mensajeExito = ref<string | null>(null)

const categorias = ref<CategoriaAdminItem[]>([])
const productos = ref<ProductoAdminItem[]>([])
const productosTotal = ref(0)
const productosPage = ref(1)
const PRODUCTOS_PAGE_SIZE = 50
const insumos = ref<InsumoAdminItem[]>([])
const alertas = ref<AlertaStockItem[]>([])
const movimientos = ref<MovimientoInventarioItem[]>([])
const movimientosTotal = ref(0)
const movimientosPage = ref(1)
const MOVIMIENTOS_PAGE_SIZE = 20
const filtroMovTipo = ref<TipoMovimientoInventario | ''>('')

function totalPages(totalCount: number, size: number): number {
  return Math.max(1, Math.ceil(totalCount / size))
}

// --- Categoría form ---
const catEditId = ref<number | null>(null)
const catForm = reactive({ nombre: '', orden: 1, activa: true })
const guardandoCat = ref(false)

// --- Producto form ---
const prodEditId = ref<number | null>(null)
const prodForm = reactive({
  categoria_id: 0,
  nombre: '',
  descripcion: '',
  precioPesos: '0.00',
  es_del_dia: false,
  permite_pedidos_demanda: false,
  tope_demanda_diario: '',
  elegible_puntos: true,
  umbral_stock_bajo: 3,
  activo: true,
})
const guardandoProd = ref(false)
const subiendoImagenId = ref<number | null>(null)

// --- Insumo form ---
const insEditId = ref<number | null>(null)
const insForm = reactive({
  nombre: '',
  unidad: 'pza',
  es_consumible_menor: false,
  umbral_stock_bajo: 5,
  activo: true,
})
const guardandoIns = ref(false)

// --- Vínculos XOR Producto-Insumo ---
const vinculoProducto = ref<ProductoAdminItem | null>(null)
const vinculos = ref<ProductoInsumoVinculoItem[]>([])
const cargandoVinculos = ref(false)
const guardandoVinculos = ref(false)
const vinculoError = ref('')
const vinculoLoadError = ref(false)

// --- Entrada de surtido ---
interface EntradaLineaDraft {
  entidad: 'PRODUCTO' | 'INSUMO'
  id: number
  cantidad: number
  costoAsignadoPesos: string
}
const entradaTipo = ref<TipoEntradaSurtido>('PAQUETE')
const entradaCostoTotalPesos = ref('0.00')
const entradaLineas = ref<EntradaLineaDraft[]>([
  { entidad: 'PRODUCTO', id: 0, cantidad: 1, costoAsignadoPesos: '' },
])
const guardandoEntrada = ref(false)

// --- Preparación del día ---
const prepForm = reactive({
  producto_id: 0,
  cantidad: 1,
  costoUnitarioPesos: '',
})
const guardandoPrep = ref(false)
const prepAdvertencias = ref<string[]>([])

// --- Ajuste físico ---
const ajusteForm = reactive({
  entidad: 'PRODUCTO' as 'PRODUCTO' | 'INSUMO',
  id: 0,
  existencia_contada: '' as string | number,
  motivo: '',
})
const guardandoAjuste = ref(false)
const ajusteAdvertencias = ref<string[]>([])

// --- Baja manual ---
const bajaForm = reactive({
  tipo: 'BAJA_MERMA' as TipoBajaInventario,
  entidad: 'PRODUCTO' as 'PRODUCTO' | 'INSUMO',
  id: 0,
  cantidad: 1,
  motivo: '',
})
const guardandoBaja = ref(false)

const tabs: Array<{ key: InvTab; label: string; testId: string }> = [
  { key: 'productos', label: 'Productos', testId: 'inv-tab-productos' },
  { key: 'categorias', label: 'Categorías', testId: 'inv-tab-categorias' },
  { key: 'insumos', label: 'Insumos', testId: 'inv-tab-insumos' },
  { key: 'entradas', label: 'Entradas y Preparaciones', testId: 'inv-tab-entradas' },
  { key: 'ajustes', label: 'Ajustes y Bajas', testId: 'inv-tab-ajustes' },
  { key: 'alertas', label: 'Alertas y Movimientos', testId: 'inv-tab-alertas' },
]

const productosDelDia = computed(() => productos.value.filter((p) => p.es_del_dia && p.activo))

function limpiarMensajes(): void {
  error.value = null
  mensajeExito.value = null
}

function nombreCategoria(categoriaId: number): string {
  return categorias.value.find((c) => c.id === categoriaId)?.nombre ?? `Cat. #${categoriaId}`
}

async function cargarTodo(): Promise<void> {
  cargando.value = true
  error.value = null
  try {
    const [cats, prods, ins, alerts, movs] = await Promise.all([
      listarCategoriasAdmin(),
      listarProductosAdmin({ page: productosPage.value, page_size: PRODUCTOS_PAGE_SIZE }),
      listarInsumosAdmin(),
      listarAlertasStockBajo(),
      listarMovimientosInventario({
        page: movimientosPage.value,
        page_size: MOVIMIENTOS_PAGE_SIZE,
        tipo: filtroMovTipo.value,
      }),
    ])
    categorias.value = cats
    productos.value = prods.items
    productosTotal.value = prods.total
    productosPage.value = prods.page
    insumos.value = ins
    alertas.value = alerts
    movimientos.value = movs.items
    movimientosTotal.value = movs.total
    movimientosPage.value = movs.page

    if (prodForm.categoria_id === 0 && cats[0]) {
      prodForm.categoria_id = cats[0].id
    }
    if (bajaForm.entidad === 'PRODUCTO' && bajaForm.id === 0 && prods.items[0]) {
      bajaForm.id = prods.items[0].id
    }
    if (ajusteForm.entidad === 'PRODUCTO' && ajusteForm.id === 0 && prods.items[0]) {
      ajusteForm.id = prods.items[0].id
    }
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible cargar los datos de inventario.')
  } finally {
    cargando.value = false
  }
}

async function recargarProductos(targetPage?: number): Promise<void> {
  if (typeof targetPage === 'number') {
    productosPage.value = Math.max(1, targetPage)
  }
  try {
    const prods = await listarProductosAdmin({
      page: productosPage.value,
      page_size: PRODUCTOS_PAGE_SIZE,
    })
    productos.value = prods.items
    productosTotal.value = prods.total
    productosPage.value = prods.page
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible cargar los productos.')
  }
}

async function recargarMovimientos(targetPage?: number): Promise<void> {
  if (typeof targetPage === 'number') {
    movimientosPage.value = Math.max(1, targetPage)
  }
  try {
    const movs = await listarMovimientosInventario({
      page: movimientosPage.value,
      page_size: MOVIMIENTOS_PAGE_SIZE,
      tipo: filtroMovTipo.value,
    })
    movimientos.value = movs.items
    movimientosTotal.value = movs.total
    movimientosPage.value = movs.page
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible cargar los movimientos.')
  }
}

// --- Categorías CRUD ---
function editarCategoria(cat: CategoriaAdminItem): void {
  catEditId.value = cat.id
  catForm.nombre = cat.nombre
  catForm.orden = cat.orden
  catForm.activa = cat.activa
}

function cancelarCategoria(): void {
  catEditId.value = null
  catForm.nombre = ''
  catForm.orden = categorias.value.length + 1
  catForm.activa = true
}

async function guardarCategoria(): Promise<void> {
  limpiarMensajes()
  if (catForm.nombre.trim().length < 2) {
    error.value = 'El nombre de la categoría debe tener al menos 2 caracteres.'
    return
  }
  guardandoCat.value = true
  try {
    if (catEditId.value !== null) {
      await actualizarCategoria(catEditId.value, {
        nombre: catForm.nombre.trim(),
        orden: Math.max(0, Math.trunc(catForm.orden)),
        activa: catForm.activa,
      })
      mensajeExito.value = 'Categoría actualizada.'
    } else {
      await crearCategoria({
        nombre: catForm.nombre.trim(),
        orden: Math.max(0, Math.trunc(catForm.orden)),
      })
      mensajeExito.value = 'Categoría creada.'
    }
    cancelarCategoria()
    await cargarTodo()
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible guardar la categoría.')
  } finally {
    guardandoCat.value = false
  }
}

// --- Productos CRUD ---
function editarProducto(prod: ProductoAdminItem): void {
  prodEditId.value = prod.id
  prodForm.categoria_id = prod.categoria_id
  prodForm.nombre = prod.nombre
  prodForm.descripcion = prod.descripcion ?? ''
  prodForm.precioPesos = formatCentavosToInput(prod.precio_centavos)
  prodForm.es_del_dia = prod.es_del_dia
  prodForm.permite_pedidos_demanda = prod.permite_pedidos_demanda
  prodForm.tope_demanda_diario = prod.tope_demanda_diario ? String(prod.tope_demanda_diario) : ''
  prodForm.elegible_puntos = prod.elegible_puntos
  prodForm.umbral_stock_bajo = prod.umbral_stock_bajo
  prodForm.activo = prod.activo
}

function cancelarProducto(): void {
  prodEditId.value = null
  prodForm.categoria_id = categorias.value[0]?.id ?? 0
  prodForm.nombre = ''
  prodForm.descripcion = ''
  prodForm.precioPesos = '0.00'
  prodForm.es_del_dia = false
  prodForm.permite_pedidos_demanda = false
  prodForm.tope_demanda_diario = ''
  prodForm.elegible_puntos = true
  prodForm.umbral_stock_bajo = 3
  prodForm.activo = true
}

async function guardarProducto(): Promise<void> {
  limpiarMensajes()
  const precioCentavos = parsePesosToCentavos(prodForm.precioPesos)
  if (prodForm.categoria_id <= 0) {
    error.value = 'Selecciona una categoría.'
    return
  }
  if (prodForm.nombre.trim().length < 2) {
    error.value = 'El nombre del producto debe tener al menos 2 caracteres.'
    return
  }
  if (precioCentavos === null) {
    error.value = 'Ingresa un precio válido con hasta 2 decimales.'
    return
  }
  guardandoProd.value = true
  try {
    const topeRaw = String(prodForm.tope_demanda_diario ?? '').trim()
    let topeDemandaDiario: number | null = null
    if (topeRaw !== '') {
      if (!/^\d+$/.test(topeRaw)) {
        error.value = 'El tope de demanda diario debe ser un número entero mayor o igual a 1.'
        return
      }
      const parsedTope = Number(topeRaw)
      if (!Number.isSafeInteger(parsedTope) || parsedTope < 1) {
        error.value = 'El tope de demanda diario debe ser un número entero mayor o igual a 1.'
        return
      }
      topeDemandaDiario = parsedTope
    }

    const basePayload = {
      categoria_id: prodForm.categoria_id,
      nombre: prodForm.nombre.trim(),
      descripcion: prodForm.descripcion.trim() || null,
      precio_centavos: precioCentavos,
      es_del_dia: prodForm.es_del_dia,
      permite_pedidos_demanda: prodForm.permite_pedidos_demanda,
      tope_demanda_diario: topeDemandaDiario,
      elegible_puntos: prodForm.elegible_puntos,
      umbral_stock_bajo: Math.max(0, Math.trunc(prodForm.umbral_stock_bajo)),
    }
    if (prodEditId.value !== null) {
      await actualizarProducto(prodEditId.value, { ...basePayload, activo: prodForm.activo })
      mensajeExito.value = 'Producto actualizado.'
    } else {
      await crearProducto(basePayload)
      mensajeExito.value = 'Producto creado.'
    }
    cancelarProducto()
    await cargarTodo()
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible guardar el producto.')
  } finally {
    guardandoProd.value = false
  }
}

async function manejarSubidaImagen(producto: ProductoAdminItem, event: Event): Promise<void> {
  limpiarMensajes()
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) {
    return
  }
  if (!ALLOWED_IMAGE_TYPES.has(file.type)) {
    error.value = 'Formato de imagen no válido. Usa WebP, PNG o JPEG.'
    input.value = ''
    return
  }
  if (file.size > MAX_IMAGE_BYTES) {
    error.value = 'La imagen excede el tamaño máximo permitido de 3 MB.'
    input.value = ''
    return
  }

  subiendoImagenId.value = producto.id
  try {
    const resp = await subirImagenProducto(producto.id, file)
    producto.imagen_url = resp.imagen_url
    mensajeExito.value = `Imagen de "${producto.nombre}" actualizada.`
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible subir la imagen del producto.')
  } finally {
    subiendoImagenId.value = null
    input.value = ''
  }
}

// --- Insumos CRUD ---
function editarInsumo(ins: InsumoAdminItem): void {
  insEditId.value = ins.id
  insForm.nombre = ins.nombre
  insForm.unidad = ins.unidad
  insForm.es_consumible_menor = ins.es_consumible_menor
  insForm.umbral_stock_bajo = ins.umbral_stock_bajo
  insForm.activo = ins.activo
}

function cancelarInsumo(): void {
  insEditId.value = null
  insForm.nombre = ''
  insForm.unidad = 'pza'
  insForm.es_consumible_menor = false
  insForm.umbral_stock_bajo = 5
  insForm.activo = true
}

async function guardarInsumo(): Promise<void> {
  limpiarMensajes()
  if (insForm.nombre.trim().length < 2) {
    error.value = 'El nombre del insumo debe tener al menos 2 caracteres.'
    return
  }
  guardandoIns.value = true
  try {
    const basePayload = {
      nombre: insForm.nombre.trim(),
      unidad: insForm.unidad.trim(),
      es_consumible_menor: insForm.es_consumible_menor,
      umbral_stock_bajo: Math.max(0, Number(insForm.umbral_stock_bajo)),
    }
    if (insEditId.value !== null) {
      await actualizarInsumo(insEditId.value, { ...basePayload, activo: insForm.activo })
      mensajeExito.value = 'Insumo actualizado.'
    } else {
      await crearInsumo(basePayload)
      mensajeExito.value = 'Insumo registrado.'
    }
    cancelarInsumo()
    await cargarTodo()
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible guardar el insumo.')
  } finally {
    guardandoIns.value = false
  }
}

// --- Vínculos XOR producto-insumo ---
const vinculosModalRef = ref<HTMLElement | null>(null)
let vinculosSeq = 0

function cerrarVinculos(): void {
  vinculosSeq += 1
  cargandoVinculos.value = false
  vinculoProducto.value = null
  vinculos.value = []
  vinculoError.value = ''
  vinculoLoadError.value = false
}

useModalFocus(computed(() => vinculoProducto.value !== null), vinculosModalRef, cerrarVinculos)

async function abrirVinculos(producto: ProductoAdminItem): Promise<void> {
  limpiarMensajes()
  const seq = ++vinculosSeq
  const targetId = producto.id
  vinculos.value = []
  vinculoError.value = ''
  vinculoLoadError.value = false
  vinculoProducto.value = producto
  cargandoVinculos.value = true
  try {
    const items = await listarVinculosInsumosProducto(targetId)
    if (seq !== vinculosSeq || vinculoProducto.value?.id !== targetId) {
      return
    }
    vinculos.value = items.map((v) => ({
      insumo_id: v.insumo_id,
      modo_consumo: v.modo_consumo,
      cantidad_por_unidad: v.modo_consumo === 'EXACTO' ? (v.cantidad_por_unidad ?? 1) : null,
      rendimiento_estimado: v.modo_consumo === 'VARIABLE' ? (v.rendimiento_estimado ?? 1) : null,
    }))
  } catch (err) {
    if (seq !== vinculosSeq || vinculoProducto.value?.id !== targetId) {
      return
    }
    const msg = extractErrorMessage(err, 'No fue posible cargar los insumos vinculados.')
    vinculoError.value = msg
    vinculoLoadError.value = true
  } finally {
    if (seq === vinculosSeq && vinculoProducto.value?.id === targetId) {
      cargandoVinculos.value = false
    }
  }
}

function cambiarModoVinculo(v: ProductoInsumoVinculoItem, modo: ModoConsumoInsumo): void {
  v.modo_consumo = modo
  if (modo === 'EXACTO') {
    v.cantidad_por_unidad = v.cantidad_por_unidad ?? 1
    v.rendimiento_estimado = null
  } else {
    v.cantidad_por_unidad = null
    v.rendimiento_estimado = v.rendimiento_estimado ?? 1
  }
}

function agregarVinculo(): void {
  const defaultInsumoId = insumos.value[0]?.id ?? 0
  vinculos.value.push({
    insumo_id: defaultInsumoId,
    modo_consumo: 'EXACTO',
    cantidad_por_unidad: 1,
    rendimiento_estimado: null,
  })
}

function eliminarVinculo(idx: number): void {
  vinculos.value.splice(idx, 1)
}

async function guardarVinculos(): Promise<void> {
  if (!vinculoProducto.value || cargandoVinculos.value || vinculoLoadError.value) {
    return
  }
  limpiarMensajes()
  vinculoError.value = ''
  const payload: ProductoInsumoVinculoItem[] = []
  for (const v of vinculos.value) {
    if (v.insumo_id <= 0) {
      vinculoError.value = 'Selecciona un insumo válido en cada vínculo.'
      return
    }
    if (v.modo_consumo === 'EXACTO') {
      const qty = Number(v.cantidad_por_unidad)
      if (!Number.isFinite(qty) || qty <= 0) {
        vinculoError.value = 'En modo EXACTO, cantidad_por_unidad debe ser mayor que 0.'
        return
      }
      payload.push({
        insumo_id: v.insumo_id,
        modo_consumo: 'EXACTO',
        cantidad_por_unidad: qty,
        rendimiento_estimado: null,
      })
    } else {
      const rend = Number(v.rendimiento_estimado)
      if (!Number.isFinite(rend) || rend <= 0) {
        vinculoError.value = 'En modo VARIABLE, rendimiento_estimado debe ser mayor que 0.'
        return
      }
      payload.push({
        insumo_id: v.insumo_id,
        modo_consumo: 'VARIABLE',
        cantidad_por_unidad: null,
        rendimiento_estimado: rend,
      })
    }
  }

  guardandoVinculos.value = true
  try {
    const resp = await reemplazarVinculosInsumosProducto(vinculoProducto.value.id, payload)
    mensajeExito.value = resp.message || 'Vínculos de insumos actualizados.'
    cerrarVinculos()
  } catch (err) {
    vinculoError.value = extractErrorMessage(err, 'No fue posible guardar los vínculos de insumos.')
  } finally {
    guardandoVinculos.value = false
  }
}

function cambiarTipoEntrada(): void {
  if (entradaTipo.value !== 'MIX') {
    for (const linea of entradaLineas.value) {
      linea.costoAsignadoPesos = ''
    }
  }
}

// --- Entradas y Preparaciones ---
function agregarLineaEntrada(): void {
  entradaLineas.value.push({ entidad: 'PRODUCTO', id: 0, cantidad: 1, costoAsignadoPesos: '' })
}

function eliminarLineaEntrada(idx: number): void {
  if (entradaLineas.value.length > 1) {
    entradaLineas.value.splice(idx, 1)
  }
}

async function enviarEntrada(): Promise<void> {
  limpiarMensajes()
  const totalCentavos = parsePesosToCentavos(entradaCostoTotalPesos.value)
  if (totalCentavos === null) {
    error.value = 'Ingresa un costo total válido con hasta 2 decimales.'
    return
  }
  const items: EntradaSurtidoLineaRequest[] = []
  for (const linea of entradaLineas.value) {
    if (linea.id <= 0 || !Number.isFinite(linea.cantidad) || linea.cantidad <= 0) {
      error.value = 'Verifica que cada línea tenga un producto/insumo y cantidad mayor a 0.'
      return
    }
    const costoManual =
      entradaTipo.value === 'MIX' && linea.costoAsignadoPesos.trim()
        ? parsePesosToCentavos(linea.costoAsignadoPesos)
        : null
    if (entradaTipo.value === 'MIX' && linea.costoAsignadoPesos.trim() && costoManual === null) {
      error.value = 'El costo asignado manual debe tener hasta 2 decimales.'
      return
    }
    items.push({
      producto_id: linea.entidad === 'PRODUCTO' ? linea.id : null,
      insumo_id: linea.entidad === 'INSUMO' ? linea.id : null,
      cantidad: Number(linea.cantidad),
      ...(entradaTipo.value === 'MIX' ? { costo_asignado_centavos: costoManual } : {}),
    })
  }

  guardandoEntrada.value = true
  try {
    const resp = await registrarEntradaSurtido({
      tipo: entradaTipo.value,
      costo_total_centavos: totalCentavos,
      items,
    })
    mensajeExito.value = resp.message || 'Entrada de surtido registrada.'
    entradaCostoTotalPesos.value = '0.00'
    entradaLineas.value = [{ entidad: 'PRODUCTO', id: 0, cantidad: 1, costoAsignadoPesos: '' }]
    await cargarTodo()
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible registrar la entrada de surtido.')
  } finally {
    guardandoEntrada.value = false
  }
}

async function enviarPreparacion(): Promise<void> {
  limpiarMensajes()
  prepAdvertencias.value = []
  if (prepForm.producto_id <= 0 || prepForm.cantidad < 1) {
    error.value = 'Selecciona un producto y una cantidad válida (>= 1).'
    return
  }
  let costoUnitario: number | null = null
  if (prepForm.costoUnitarioPesos.trim()) {
    costoUnitario = parsePesosToCentavos(prepForm.costoUnitarioPesos)
    if (costoUnitario === null) {
      error.value = 'El costo unitario opcional debe tener hasta 2 decimales.'
      return
    }
  }
  guardandoPrep.value = true
  try {
    const resp = await registrarPreparacionDia({
      producto_id: prepForm.producto_id,
      cantidad: Math.trunc(prepForm.cantidad),
      costo_unitario_centavos: costoUnitario,
    })
    prepAdvertencias.value = resp.advertencias_insumos
    mensajeExito.value = `Preparación registrada. Stock físico: ${resp.stock_fisico}. Costo sugerido: ${formatMxnFromCentavos(resp.costo_sugerido_centavos)}.`
    prepForm.cantidad = 1
    prepForm.costoUnitarioPesos = ''
    await cargarTodo()
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible registrar la preparación.')
  } finally {
    guardandoPrep.value = false
  }
}

// --- Ajustes y Bajas ---
async function enviarAjuste(): Promise<void> {
  limpiarMensajes()
  ajusteAdvertencias.value = []
  if (ajusteForm.id <= 0) {
    error.value = 'Selecciona un producto o insumo para ajustar.'
    return
  }
  const contadaRaw = String(ajusteForm.existencia_contada ?? '').trim()
  if (contadaRaw === '') {
    error.value = 'Ingresa la existencia física contada.'
    return
  }
  const contadaNum = Number(contadaRaw)
  if (!Number.isFinite(contadaNum) || contadaNum < 0) {
    error.value = 'La existencia física contada debe ser un número mayor o igual a 0.'
    return
  }
  if (ajusteForm.motivo.trim().length < 3) {
    error.value = 'El motivo del ajuste debe tener al menos 3 caracteres.'
    return
  }
  guardandoAjuste.value = true
  try {
    const resp = await registrarAjusteFisico({
      producto_id: ajusteForm.entidad === 'PRODUCTO' ? ajusteForm.id : null,
      insumo_id: ajusteForm.entidad === 'INSUMO' ? ajusteForm.id : null,
      existencia_contada: contadaNum,
      motivo: ajusteForm.motivo.trim(),
    })
    ajusteAdvertencias.value = resp.advertencias
    mensajeExito.value = `Ajuste físico registrado (#${resp.movimiento_id}).`
    ajusteForm.motivo = ''
    ajusteForm.existencia_contada = ''
    await cargarTodo()
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible registrar el ajuste físico.')
  } finally {
    guardandoAjuste.value = false
  }
}

async function enviarBaja(): Promise<void> {
  limpiarMensajes()
  if (bajaForm.id <= 0) {
    error.value = 'Selecciona un producto o insumo.'
    return
  }
  if (!Number.isFinite(bajaForm.cantidad) || bajaForm.cantidad <= 0) {
    error.value = 'La cantidad debe ser mayor a 0.'
    return
  }
  if (bajaForm.motivo.trim().length < 3) {
    error.value = 'El motivo debe tener al menos 3 caracteres.'
    return
  }
  guardandoBaja.value = true
  try {
    await registrarBajaInventario({
      tipo: bajaForm.tipo,
      producto_id: bajaForm.entidad === 'PRODUCTO' ? bajaForm.id : null,
      insumo_id: bajaForm.entidad === 'INSUMO' ? bajaForm.id : null,
      cantidad: Number(bajaForm.cantidad),
      motivo: bajaForm.motivo.trim(),
    })
    mensajeExito.value = `Baja ${bajaForm.tipo} registrada correctamente.`
    bajaForm.motivo = ''
    bajaForm.cantidad = 1
    await cargarTodo()
  } catch (err) {
    error.value = extractErrorMessage(err, 'No fue posible registrar la baja de inventario.')
  } finally {
    guardandoBaja.value = false
  }
}

onMounted(() => {
  void cargarTodo()
})
</script>

<template>
  <div class="space-y-6">
    <header class="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
      <div class="min-w-0 space-y-1">
        <p class="font-mono text-[11px] font-bold uppercase tracking-[0.14em] text-cyan-bone">
          Consola administrativa · E1
        </p>
        <h1 class="font-display text-[28px] font-black uppercase leading-none tracking-[0.04em] text-ink-bone lg:text-[40px]">
          Inventario y stock
        </h1>
        <p class="font-body text-sm text-muted-bone">
          Gestión de productos, categorías, insumos, entradas, preparaciones, ajustes y alertas.
        </p>
      </div>
      <BaseButton variant="outline-bone" compact on-bone :loading="cargando" @click="cargarTodo">
        <RefreshCw class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
        <span>Recargar</span>
      </BaseButton>
    </header>

    <!-- Pestañas -->
    <nav
      role="tablist"
      class="flex gap-1 overflow-x-auto border-b-2 border-naval-hull pb-px"
      aria-label="Secciones de inventario"
    >
      <button
        v-for="tab in tabs"
        :key="tab.key"
        role="tab"
        :aria-selected="tabActiva === tab.key"
        :data-testid="tab.testId"
        type="button"
        class="min-h-[44px] shrink-0 border-b-2 px-3 font-mono text-[11px] font-bold uppercase tracking-[0.1em] transition-colors focus-visible:outline-2 focus-visible:outline-cyan-bone"
        :class="
          tabActiva === tab.key
            ? 'border-cyan-bone bg-naval-hull text-holo-cyan'
            : 'border-transparent text-ink-bone hover:bg-bone-well'
        "
        @click="tabActiva = tab.key"
      >
        {{ tab.label }}
      </button>
    </nav>

    <div
      v-if="error"
      role="alert"
      class="border-[1.5px] border-alert-bone bg-bone-note px-4 py-3 font-body text-sm font-semibold text-alert-bone"
    >
      {{ error }}
    </div>

    <div
      v-if="mensajeExito"
      role="status"
      class="border-[1.5px] border-ok-bone bg-bone-note px-4 py-3 font-body text-sm font-semibold text-ok-bone"
    >
      {{ mensajeExito }}
    </div>

    <!-- TAB 1: PRODUCTOS -->
    <section v-show="tabActiva === 'productos'" class="space-y-4">
      <ArmorPlate class="space-y-4">
        <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          {{ prodEditId !== null ? `Editar producto #${prodEditId}` : 'Nuevo producto' }}
        </h2>
        <form class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3" @submit.prevent="guardarProducto">
          <div class="space-y-1">
            <label for="inv-prod-cat" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Categoría
            </label>
            <select
              id="inv-prod-cat"
              v-model.number="prodForm.categoria_id"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            >
              <option v-for="cat in categorias" :key="cat.id" :value="cat.id">{{ cat.nombre }}</option>
            </select>
          </div>
          <div class="space-y-1">
            <label for="inv-prod-nombre" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Nombre
            </label>
            <input
              id="inv-prod-nombre"
              v-model="prodForm.nombre"
              type="text"
              maxlength="120"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="space-y-1">
            <label for="inv-prod-precio" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Precio (MXN)
            </label>
            <input
              id="inv-prod-precio"
              v-model="prodForm.precioPesos"
              type="text"
              inputmode="decimal"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="space-y-1 sm:col-span-2">
            <label for="inv-prod-desc" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Descripción
            </label>
            <input
              id="inv-prod-desc"
              v-model="prodForm.descripcion"
              type="text"
              maxlength="500"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="space-y-1">
            <label for="inv-prod-umbral" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Umbral stock bajo
            </label>
            <input
              id="inv-prod-umbral"
              v-model.number="prodForm.umbral_stock_bajo"
              type="number"
              min="0"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="space-y-1">
            <label for="inv-prod-tope" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Tope demanda diario (opcional)
            </label>
            <input
              id="inv-prod-tope"
              v-model="prodForm.tope_demanda_diario"
              type="number"
              min="1"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="flex flex-wrap items-center gap-4 sm:col-span-2 lg:col-span-2">
            <label class="flex cursor-pointer items-center gap-2 font-body text-xs text-bone-canvas">
              <input v-model="prodForm.es_del_dia" type="checkbox" class="h-4 w-4 accent-amber-core" />
              <span>Preparado del día (interno)</span>
            </label>
            <label class="flex cursor-pointer items-center gap-2 font-body text-xs text-bone-canvas">
              <input v-model="prodForm.permite_pedidos_demanda" type="checkbox" class="h-4 w-4 accent-amber-core" />
              <span>Permite bajo demanda</span>
            </label>
            <label class="flex cursor-pointer items-center gap-2 font-body text-xs text-bone-canvas">
              <input v-model="prodForm.elegible_puntos" type="checkbox" class="h-4 w-4 accent-amber-core" />
              <span>Elegible puntos</span>
            </label>
            <label v-if="prodEditId !== null" class="flex cursor-pointer items-center gap-2 font-body text-xs text-bone-canvas">
              <input v-model="prodForm.activo" type="checkbox" class="h-4 w-4 accent-amber-core" />
              <span>Activo</span>
            </label>
          </div>
          <div class="flex flex-wrap justify-end gap-2 sm:col-span-2 lg:col-span-3">
            <BaseButton v-if="prodEditId !== null" variant="outline" compact @click="cancelarProducto">
              Cancelar
            </BaseButton>
            <BaseButton variant="primary" type="submit" :loading="guardandoProd">
              <Plus class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
              <span>{{ prodEditId !== null ? 'Guardar cambios' : 'Crear producto' }}</span>
            </BaseButton>
          </div>
        </form>
      </ArmorPlate>

      <ArmorPlate class="overflow-x-auto">
        <div v-if="productos.length === 0" class="py-6 text-center font-body text-sm text-mist-dark">
          No hay productos registrados todavía.
        </div>
        <table v-else class="w-full min-w-[760px] border-collapse text-left font-body text-sm">
          <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase tracking-[0.12em] text-mist-dark">
            <tr>
              <th class="py-2 pr-3">Producto</th>
              <th class="py-2 pr-3">Categoría</th>
              <th class="py-2 pr-3 text-right">Precio</th>
              <th class="py-2 pr-3 text-right">Costo prom.</th>
              <th class="py-2 pr-3 text-right">Stock libre</th>
              <th class="py-2 pr-3">Estado</th>
              <th class="py-2 text-right">Acciones</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-cyan-signal/15">
            <tr v-for="prod in productos" :key="prod.id">
              <td class="py-2.5 pr-3">
                <p class="font-semibold text-bone-canvas">{{ prod.nombre }}</p>
                <p class="font-mono text-[11px] text-mist-dark">
                  Físico: {{ prod.stock_fisico }} · Res: {{ prod.stock_reservado }}
                </p>
              </td>
              <td class="py-2.5 pr-3 text-xs text-mist-dark">{{ nombreCategoria(prod.categoria_id) }}</td>
              <td class="py-2.5 pr-3 text-right font-mono text-sm font-bold tabular-nums text-amber-core">
                {{ formatMxnFromCentavos(prod.precio_centavos) }}
              </td>
              <td class="py-2.5 pr-3 text-right font-mono text-xs tabular-nums text-mist-dark">
                {{ formatMxnFromCentavos(prod.costo_promedio_centavos) }}
              </td>
              <td class="py-2.5 pr-3 text-right">
                <StatusTag :variant="prod.stock_libre <= prod.umbral_stock_bajo ? 'danger' : 'ok'">
                  {{ prod.stock_libre }}
                </StatusTag>
              </td>
              <td class="py-2.5 pr-3">
                <StatusTag :variant="prod.activo ? 'cyan' : 'neutral'">
                  {{ prod.activo ? 'Activo' : 'Inactivo' }}
                </StatusTag>
              </td>
              <td class="py-2.5 text-right">
                <div class="inline-flex flex-wrap items-center justify-end gap-2">
                  <button
                    type="button"
                    class="min-h-[34px] border border-mist-dark/35 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-bone-canvas hover:border-holo-cyan hover:text-holo-cyan"
                    @click="editarProducto(prod)"
                  >
                    Editar
                  </button>
                  <button
                    type="button"
                    :data-testid="`inv-open-insumos-${prod.id}`"
                    class="inline-flex min-h-[34px] items-center gap-1 border border-holo-cyan/40 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-holo-cyan hover:border-holo-cyan"
                    @click="abrirVinculos(prod)"
                  >
                    <Link2 class="h-3.5 w-3.5" :stroke-width="2" aria-hidden="true" />
                    <span>Insumos</span>
                  </button>
                  <label
                    class="inline-flex min-h-[34px] cursor-pointer items-center gap-1 border border-amber-core/50 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-amber-core hover:border-amber-core focus-within:outline-2 focus-within:outline-offset-2 focus-within:outline-holo-cyan"
                  >
                    <Upload class="h-3.5 w-3.5" :stroke-width="2" aria-hidden="true" />
                    <span>{{ subiendoImagenId === prod.id ? 'Subiendo...' : 'Imagen' }}</span>
                    <input
                      :data-testid="`inv-imagen-input-${prod.id}`"
                      type="file"
                      accept="image/webp,image/png,image/jpeg"
                      class="sr-only"
                      @change="manejarSubidaImagen(prod, $event)"
                    />
                  </label>
                </div>
              </td>
            </tr>
          </tbody>
        </table>
        <div
          v-if="productosTotal > 0"
          class="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-cyan-signal/20 pt-3"
        >
          <span class="font-mono text-[11px] uppercase text-mist-dark">
            Página {{ productosPage }} de {{ totalPages(productosTotal, PRODUCTOS_PAGE_SIZE) }}
          </span>
          <div class="flex gap-2">
            <BaseButton
              variant="outline"
              compact
              :disabled="cargando || productosPage <= 1"
              @click="recargarProductos(productosPage - 1)"
            >
              Anterior
            </BaseButton>
            <BaseButton
              variant="outline"
              compact
              :disabled="cargando || productosPage >= totalPages(productosTotal, PRODUCTOS_PAGE_SIZE)"
              @click="recargarProductos(productosPage + 1)"
            >
              Siguiente
            </BaseButton>
          </div>
        </div>
      </ArmorPlate>
    </section>

    <!-- TAB 2: CATEGORÍAS -->
    <section v-show="tabActiva === 'categorias'" class="space-y-4">
      <ArmorPlate class="space-y-4">
        <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          {{ catEditId !== null ? `Editar categoría #${catEditId}` : 'Nueva categoría' }}
        </h2>
        <form class="grid gap-3 sm:grid-cols-3" @submit.prevent="guardarCategoria">
          <div class="space-y-1 sm:col-span-2">
            <label for="inv-cat-nombre" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Nombre
            </label>
            <input
              id="inv-cat-nombre"
              v-model="catForm.nombre"
              type="text"
              maxlength="80"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="space-y-1">
            <label for="inv-cat-orden" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Orden
            </label>
            <input
              id="inv-cat-orden"
              v-model.number="catForm.orden"
              type="number"
              min="0"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <label v-if="catEditId !== null" class="flex cursor-pointer items-center gap-2 font-body text-xs text-bone-canvas">
            <input v-model="catForm.activa" type="checkbox" class="h-4 w-4 accent-amber-core" />
            <span>Activa</span>
          </label>
          <div class="flex flex-wrap justify-end gap-2 sm:col-span-3">
            <BaseButton v-if="catEditId !== null" variant="outline" compact @click="cancelarCategoria">
              Cancelar
            </BaseButton>
            <BaseButton variant="primary" type="submit" :loading="guardandoCat">
              {{ catEditId !== null ? 'Guardar categoría' : 'Crear categoría' }}
            </BaseButton>
          </div>
        </form>
      </ArmorPlate>

      <ArmorPlate class="overflow-x-auto">
        <table class="w-full min-w-[420px] border-collapse text-left font-body text-sm">
          <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase text-mist-dark">
            <tr>
              <th class="py-2 pr-3">Nombre</th>
              <th class="py-2 pr-3 text-right">Orden</th>
              <th class="py-2 pr-3">Estado</th>
              <th class="py-2 text-right">Acción</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-cyan-signal/15">
            <tr v-for="cat in categorias" :key="cat.id">
              <td class="py-2.5 pr-3 font-semibold text-bone-canvas">{{ cat.nombre }}</td>
              <td class="py-2.5 pr-3 text-right font-mono text-xs tabular-nums text-mist-dark">{{ cat.orden }}</td>
              <td class="py-2.5 pr-3">
                <StatusTag :variant="cat.activa ? 'ok' : 'neutral'">
                  {{ cat.activa ? 'Activa' : 'Inactiva' }}
                </StatusTag>
              </td>
              <td class="py-2.5 text-right">
                <button
                  type="button"
                  class="min-h-[34px] border border-mist-dark/35 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-bone-canvas hover:border-holo-cyan"
                  @click="editarCategoria(cat)"
                >
                  Editar
                </button>
              </td>
            </tr>
          </tbody>
        </table>
      </ArmorPlate>
    </section>

    <!-- TAB 3: INSUMOS -->
    <section v-show="tabActiva === 'insumos'" class="space-y-4">
      <ArmorPlate class="space-y-4">
        <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          {{ insEditId !== null ? `Editar insumo #${insEditId}` : 'Nuevo insumo interno' }}
        </h2>
        <form class="grid gap-3 sm:grid-cols-2 lg:grid-cols-4" @submit.prevent="guardarInsumo">
          <div class="space-y-1 sm:col-span-2">
            <label for="inv-ins-nombre" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Nombre
            </label>
            <input
              id="inv-ins-nombre"
              v-model="insForm.nombre"
              type="text"
              maxlength="120"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="space-y-1">
            <label for="inv-ins-unidad" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Unidad
            </label>
            <input
              id="inv-ins-unidad"
              v-model="insForm.unidad"
              type="text"
              maxlength="24"
              placeholder="kg, L, pza..."
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="space-y-1">
            <label for="inv-ins-umbral" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Umbral stock bajo
            </label>
            <input
              id="inv-ins-umbral"
              v-model.number="insForm.umbral_stock_bajo"
              type="number"
              step="0.001"
              min="0"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
            />
          </div>
          <div class="flex flex-wrap items-center gap-4 sm:col-span-2 lg:col-span-3">
            <label class="flex cursor-pointer items-center gap-2 font-body text-xs text-bone-canvas">
              <input v-model="insForm.es_consumible_menor" type="checkbox" class="h-4 w-4 accent-amber-core" />
              <span>Consumible menor (excluido de Pérdida por merma)</span>
            </label>
            <label v-if="insEditId !== null" class="flex cursor-pointer items-center gap-2 font-body text-xs text-bone-canvas">
              <input v-model="insForm.activo" type="checkbox" class="h-4 w-4 accent-amber-core" />
              <span>Activo</span>
            </label>
          </div>
          <div class="flex justify-end gap-2">
            <BaseButton v-if="insEditId !== null" variant="outline" compact @click="cancelarInsumo">
              Cancelar
            </BaseButton>
            <BaseButton variant="primary" type="submit" :loading="guardandoIns">
              {{ insEditId !== null ? 'Guardar insumo' : 'Registrar insumo' }}
            </BaseButton>
          </div>
        </form>
      </ArmorPlate>

      <ArmorPlate class="overflow-x-auto">
        <div v-if="insumos.length === 0" class="py-6 text-center font-body text-sm text-mist-dark">
          No hay insumos registrados todavía.
        </div>
        <table v-else class="w-full min-w-[600px] border-collapse text-left font-body text-sm">
          <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase text-mist-dark">
            <tr>
              <th class="py-2 pr-3">Insumo</th>
              <th class="py-2 pr-3 text-right">Stock físico</th>
              <th class="py-2 pr-3 text-right">Costo prom.</th>
              <th class="py-2 pr-3">Tipo</th>
              <th class="py-2 text-right">Acción</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-cyan-signal/15">
            <tr v-for="ins in insumos" :key="ins.id">
              <td class="py-2.5 pr-3 font-semibold text-bone-canvas">
                {{ ins.nombre }} <span class="font-mono text-xs text-mist-dark">({{ ins.unidad }})</span>
              </td>
              <td class="py-2.5 pr-3 text-right font-mono text-xs tabular-nums text-holo-cyan">
                {{ ins.stock_fisico }}
              </td>
              <td class="py-2.5 pr-3 text-right font-mono text-xs tabular-nums text-amber-core">
                {{ formatMxnFromCentavos(ins.costo_promedio_centavos) }}
              </td>
              <td class="py-2.5 pr-3">
                <StatusTag :variant="ins.es_consumible_menor ? 'neutral' : 'steel'">
                  {{ ins.es_consumible_menor ? 'Consumible menor' : 'Vinculable' }}
                </StatusTag>
              </td>
              <td class="py-2.5 text-right">
                <button
                  type="button"
                  class="min-h-[34px] border border-mist-dark/35 px-2.5 py-1 font-mono text-[11px] font-bold uppercase text-bone-canvas hover:border-holo-cyan"
                  @click="editarInsumo(ins)"
                >
                  Editar
                </button>
              </td>
            </tr>
          </tbody>
        </table>
      </ArmorPlate>
    </section>

    <!-- TAB 4: ENTRADAS Y PREPARACIONES -->
    <section v-show="tabActiva === 'entradas'" class="grid gap-6 lg:grid-cols-2">
      <ArmorPlate class="space-y-4">
        <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          Entrada de surtido (PAQUETE / MIX)
        </h2>
        <form class="space-y-3" @submit.prevent="enviarEntrada">
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="space-y-1">
              <label for="inv-ent-tipo" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Tipo de entrada
              </label>
              <select
                id="inv-ent-tipo"
                v-model="entradaTipo"
                class="h-11 w-full min-w-0 border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
                @change="cambiarTipoEntrada"
              >
                <option value="PAQUETE">PAQUETE</option>
                <option value="MIX">MIX</option>
              </select>
            </div>
            <div class="space-y-1">
              <label for="inv-ent-total" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Costo total (MXN)
              </label>
              <input
                id="inv-ent-total"
                v-model="entradaCostoTotalPesos"
                type="text"
                inputmode="decimal"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
          </div>

          <div
            v-for="(linea, idx) in entradaLineas"
            :key="idx"
            class="grid gap-2 border border-cyan-signal/20 bg-void-console p-3 sm:grid-cols-4"
          >
            <select
              v-model="linea.entidad"
              :aria-label="`Tipo de entidad línea ${idx + 1}`"
              class="h-11 w-full min-w-0 border border-mist-dark/35 bg-armor-plate px-2 font-body text-xs text-bone-canvas"
              @change="linea.id = 0"
            >
              <option value="PRODUCTO">Producto</option>
              <option value="INSUMO">Insumo</option>
            </select>
            <select
              v-model.number="linea.id"
              :aria-label="`Elemento línea ${idx + 1}`"
              class="h-11 w-full min-w-0 border border-mist-dark/35 bg-armor-plate px-2 font-body text-xs text-bone-canvas"
            >
              <option :value="0">Seleccionar...</option>
              <template v-if="linea.entidad === 'PRODUCTO'">
                <option v-for="p in productos" :key="p.id" :value="p.id">{{ p.nombre }}</option>
              </template>
              <template v-else>
                <option v-for="i in insumos" :key="i.id" :value="i.id">{{ i.nombre }}</option>
              </template>
            </select>
            <input
              v-model.number="linea.cantidad"
              :aria-label="`Cantidad línea ${idx + 1}`"
              type="number"
              :step="linea.entidad === 'INSUMO' ? '0.001' : '1'"
              :min="linea.entidad === 'INSUMO' ? '0.001' : '1'"
              class="h-11 w-full min-w-0 border border-mist-dark/35 bg-armor-plate px-2 font-mono text-xs tabular-nums text-bone-canvas"
            />
            <div class="flex gap-1">
              <input
                v-if="entradaTipo === 'MIX'"
                v-model="linea.costoAsignadoPesos"
                :aria-label="`Costo manual MXN línea ${idx + 1}`"
                type="text"
                inputmode="decimal"
                placeholder="Costo opc."
                class="h-11 min-w-0 flex-1 border border-mist-dark/35 bg-armor-plate px-2 font-mono text-xs tabular-nums text-bone-canvas placeholder:text-mist-dark"
              />
              <button
                v-if="entradaLineas.length > 1"
                type="button"
                class="inline-flex h-11 w-11 shrink-0 items-center justify-center border border-alert-dark/50 text-alert-dark"
                :aria-label="`Eliminar línea ${idx + 1}`"
                @click="eliminarLineaEntrada(idx)"
              >
                <Trash2 class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
              </button>
            </div>
          </div>

          <div class="flex flex-wrap justify-between gap-2">
            <BaseButton variant="outline" compact @click="agregarLineaEntrada">
              <Plus class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
              <span>Agregar línea</span>
            </BaseButton>
            <BaseButton variant="primary" type="submit" :loading="guardandoEntrada">
              Registrar entrada
            </BaseButton>
          </div>
        </form>
      </ArmorPlate>

      <ArmorPlate class="space-y-4">
        <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          Preparación del día
        </h2>
        <p class="font-body text-xs text-mist-dark">
          Incrementa stock físico de productos preparados del día y descuenta insumos vinculados con advertencias no bloqueantes.
        </p>
        <form class="space-y-3" @submit.prevent="enviarPreparacion">
          <div class="space-y-1">
            <label for="inv-prep-prod" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Producto del día
            </label>
            <select
              id="inv-prep-prod"
              v-model.number="prepForm.producto_id"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas focus:border-holo-cyan focus:outline-none"
            >
              <option :value="0">Seleccionar...</option>
              <option v-for="p in productosDelDia" :key="p.id" :value="p.id">{{ p.nombre }}</option>
            </select>
          </div>
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="space-y-1">
              <label for="inv-prep-qty" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Cantidad preparada
              </label>
              <input
                id="inv-prep-qty"
                v-model.number="prepForm.cantidad"
                type="number"
                min="1"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas focus:border-holo-cyan focus:outline-none"
              />
            </div>
            <div class="space-y-1">
              <label for="inv-prep-costo" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Costo unitario MXN (opcional)
              </label>
              <input
                id="inv-prep-costo"
                v-model="prepForm.costoUnitarioPesos"
                type="text"
                inputmode="decimal"
                placeholder="Sugerido automático"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas placeholder:text-mist-dark focus:border-holo-cyan focus:outline-none"
              />
            </div>
          </div>

          <ul v-if="prepAdvertencias.length > 0" class="space-y-1 border border-amber-core/60 bg-void-console p-3 text-xs text-amber-core">
            <li v-for="(adv, idx) in prepAdvertencias" :key="idx">{{ adv }}</li>
          </ul>

          <BaseButton variant="primary" type="submit" :loading="guardandoPrep">
            Registrar preparación
          </BaseButton>
        </form>
      </ArmorPlate>
    </section>

    <!-- TAB 5: AJUSTES Y BAJAS -->
    <section v-show="tabActiva === 'ajustes'" class="grid gap-6 lg:grid-cols-2">
      <ArmorPlate class="space-y-4">
        <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          Ajuste por conteo físico
        </h2>
        <form class="space-y-3" @submit.prevent="enviarAjuste">
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="space-y-1">
              <label for="inv-aju-entidad" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Tipo
              </label>
              <select
                id="inv-aju-entidad"
                v-model="ajusteForm.entidad"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas"
                @change="ajusteForm.id = 0"
              >
                <option value="PRODUCTO">Producto</option>
                <option value="INSUMO">Insumo</option>
              </select>
            </div>
            <div class="space-y-1">
              <label for="inv-aju-item" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Elemento
              </label>
              <select
                id="inv-aju-item"
                v-model.number="ajusteForm.id"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas"
              >
                <option :value="0">Seleccionar...</option>
                <template v-if="ajusteForm.entidad === 'PRODUCTO'">
                  <option v-for="p in productos" :key="p.id" :value="p.id">{{ p.nombre }}</option>
                </template>
                <template v-else>
                  <option v-for="i in insumos" :key="i.id" :value="i.id">{{ i.nombre }}</option>
                </template>
              </select>
            </div>
          </div>
          <div class="space-y-1">
            <label for="inv-aju-contada" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Existencia física contada
            </label>
            <input
              id="inv-aju-contada"
              v-model="ajusteForm.existencia_contada"
              type="number"
              :step="ajusteForm.entidad === 'INSUMO' ? '0.001' : '1'"
              min="0"
              class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas"
            />
          </div>
          <div class="space-y-1">
            <label for="inv-aju-motivo" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Motivo obligatorio
            </label>
            <textarea
              id="inv-aju-motivo"
              v-model="ajusteForm.motivo"
              rows="2"
              maxlength="500"
              class="w-full border border-mist-dark/35 bg-void-console px-3 py-2 font-body text-sm text-bone-canvas"
            />
          </div>
          <ul v-if="ajusteAdvertencias.length > 0" class="space-y-1 border border-amber-core/60 bg-void-console p-3 text-xs text-amber-core">
            <li v-for="(adv, idx) in ajusteAdvertencias" :key="idx">{{ adv }}</li>
          </ul>
          <BaseButton variant="primary" type="submit" :loading="guardandoAjuste">
            Registrar ajuste físico
          </BaseButton>
        </form>
      </ArmorPlate>

      <ArmorPlate class="space-y-4">
        <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
          Baja manual (Merma / Autoconsumo)
        </h2>
        <form class="space-y-3" @submit.prevent="enviarBaja">
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="space-y-1">
              <label for="inv-baja-tipo" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Tipo de baja
              </label>
              <select
                id="inv-baja-tipo"
                v-model="bajaForm.tipo"
                data-testid="inv-baja-tipo"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas"
              >
                <option value="BAJA_MERMA">Merma (BAJA_MERMA)</option>
                <option value="BAJA_AUTOCONSUMO">Autoconsumo (BAJA_AUTOCONSUMO)</option>
              </select>
            </div>
            <div class="space-y-1">
              <label for="inv-baja-entidad" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Entidad
              </label>
              <select
                id="inv-baja-entidad"
                v-model="bajaForm.entidad"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas"
                @change="bajaForm.id = 0"
              >
                <option value="PRODUCTO">Producto</option>
                <option value="INSUMO">Insumo</option>
              </select>
            </div>
          </div>
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="space-y-1">
              <label for="inv-baja-item" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                {{ bajaForm.entidad === 'PRODUCTO' ? 'Producto' : 'Insumo' }}
              </label>
              <select
                id="inv-baja-item"
                v-model.number="bajaForm.id"
                data-testid="inv-baja-producto"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-body text-sm text-bone-canvas"
              >
                <option :value="0">Seleccionar...</option>
                <template v-if="bajaForm.entidad === 'PRODUCTO'">
                  <option v-for="p in productos" :key="p.id" :value="p.id">{{ p.nombre }}</option>
                </template>
                <template v-else>
                  <option v-for="i in insumos" :key="i.id" :value="i.id">{{ i.nombre }}</option>
                </template>
              </select>
            </div>
            <div class="space-y-1">
              <label for="inv-baja-cantidad" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
                Cantidad
              </label>
              <input
                id="inv-baja-cantidad"
                v-model.number="bajaForm.cantidad"
                data-testid="inv-baja-cantidad"
                type="number"
                :step="bajaForm.entidad === 'INSUMO' ? '0.001' : '1'"
                :min="bajaForm.entidad === 'INSUMO' ? '0.001' : '1'"
                class="h-11 w-full border border-mist-dark/35 bg-void-console px-3 font-mono text-sm tabular-nums text-bone-canvas"
              />
            </div>
          </div>
          <div class="space-y-1">
            <label for="inv-baja-motivo" class="block font-mono text-[11px] font-bold uppercase text-mist-dark">
              Motivo obligatorio
            </label>
            <textarea
              id="inv-baja-motivo"
              v-model="bajaForm.motivo"
              data-testid="inv-baja-motivo"
              rows="2"
              maxlength="500"
              class="w-full border border-mist-dark/35 bg-void-console px-3 py-2 font-body text-sm text-bone-canvas"
            />
          </div>
          <BaseButton variant="danger-outline" type="submit" data-testid="inv-baja-submit" :loading="guardandoBaja">
            Registrar baja
          </BaseButton>
        </form>
      </ArmorPlate>
    </section>

    <!-- TAB 6: ALERTAS Y MOVIMIENTOS -->
    <section v-show="tabActiva === 'alertas'" class="space-y-6">
      <ArmorPlate class="space-y-3">
        <div class="flex items-center gap-2">
          <AlertTriangle class="h-5 w-5 text-alert-dark" :stroke-width="2" aria-hidden="true" />
          <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
            Alertas de stock bajo ({{ alertas.length }})
          </h2>
        </div>
        <p v-if="alertas.length === 0" class="font-body text-sm text-ok-dark">
          Todos los productos e insumos se encuentran sobre su umbral mínimo.
        </p>
        <ul v-else class="divide-y divide-cyan-signal/15">
          <li
            v-for="al in alertas"
            :key="`${al.entidad}-${al.id}`"
            class="flex flex-wrap items-center justify-between gap-2 py-2.5"
          >
            <div class="flex items-center gap-2">
              <StatusTag variant="danger">{{ al.entidad }}</StatusTag>
              <span class="font-body text-sm font-semibold text-bone-canvas">{{ al.nombre }}</span>
            </div>
            <span class="font-mono text-xs tabular-nums text-alert-dark">
              Actual: {{ al.stock_actual }} / Umbral: {{ al.umbral_stock_bajo }}
            </span>
          </li>
        </ul>
      </ArmorPlate>

      <ArmorPlate class="space-y-3">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <h2 class="font-display text-xl font-extrabold uppercase text-bone-canvas">
            Movimientos de inventario ({{ movimientosTotal }})
          </h2>
          <div class="flex items-center gap-2">
            <label for="inv-mov-tipo" class="sr-only">Filtrar tipo de movimiento</label>
            <select
              id="inv-mov-tipo"
              v-model="filtroMovTipo"
              class="h-11 min-w-0 border border-mist-dark/35 bg-void-console px-3 font-body text-xs text-bone-canvas"
              @change="recargarMovimientos(1)"
            >
              <option value="">Todos los tipos</option>
              <option value="ENTRADA_PAQUETE">ENTRADA_PAQUETE</option>
              <option value="ENTRADA_MIX">ENTRADA_MIX</option>
              <option value="PREPARACION_DIA">PREPARACION_DIA</option>
              <option value="VENTA">VENTA</option>
              <option value="BAJA_MERMA">BAJA_MERMA</option>
              <option value="BAJA_AUTOCONSUMO">BAJA_AUTOCONSUMO</option>
              <option value="AJUSTE_FISICO">AJUSTE_FISICO</option>
              <option value="DEVOLUCION">DEVOLUCION</option>
            </select>
          </div>
        </div>

        <p v-if="movimientos.length === 0" class="py-4 text-center font-body text-sm text-mist-dark">
          Sin movimientos registrados para el filtro seleccionado.
        </p>

        <div v-else class="overflow-x-auto">
          <table class="w-full min-w-[680px] border-collapse text-left font-body text-sm">
            <thead class="border-b border-cyan-signal/20 font-mono text-[11px] uppercase text-mist-dark">
              <tr>
                <th class="py-2 pr-3">ID</th>
                <th class="py-2 pr-3">Tipo</th>
                <th class="py-2 pr-3">Sub-stock</th>
                <th class="py-2 pr-3 text-right">Delta</th>
                <th class="py-2 pr-3 text-right">Costo u.</th>
                <th class="py-2 pr-3">Motivo</th>
                <th class="py-2">Fecha</th>
              </tr>
            </thead>
            <tbody class="divide-y divide-cyan-signal/15">
              <tr v-for="mov in movimientos" :key="mov.id">
                <td class="py-2.5 pr-3 font-mono text-xs text-mist-dark">#{{ mov.id }}</td>
                <td class="py-2.5 pr-3 font-mono text-xs font-bold text-holo-cyan">{{ mov.tipo }}</td>
                <td class="py-2.5 pr-3 font-mono text-xs text-mist-dark">{{ mov.sub_stock }}</td>
                <td
                  class="py-2.5 pr-3 text-right font-mono text-xs font-bold tabular-nums"
                  :class="mov.cantidad_delta < 0 ? 'text-alert-dark' : 'text-ok-dark'"
                >
                  {{ mov.cantidad_delta > 0 ? `+${mov.cantidad_delta}` : mov.cantidad_delta }}
                </td>
                <td class="py-2.5 pr-3 text-right font-mono text-xs tabular-nums text-amber-core">
                  {{ formatMxnFromCentavos(mov.costo_unitario_centavos) }}
                </td>
                <td class="py-2.5 pr-3 text-xs text-mist-dark">{{ mov.motivo ?? '—' }}</td>
                <td class="py-2.5 font-mono text-xs text-mist-dark">
                  {{ safeFormatDateTime(mov.creado_en, formatFechaHoraMx) }}
                </td>
              </tr>
            </tbody>
          </table>
          <div class="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-cyan-signal/20 pt-3">
            <span class="font-mono text-[11px] uppercase text-mist-dark">
              Página {{ movimientosPage }} de {{ totalPages(movimientosTotal, MOVIMIENTOS_PAGE_SIZE) }}
            </span>
            <div class="flex gap-2">
              <BaseButton
                variant="outline"
                compact
                :disabled="cargando || movimientosPage <= 1"
                @click="recargarMovimientos(movimientosPage - 1)"
              >
                Anterior
              </BaseButton>
              <BaseButton
                variant="outline"
                compact
                :disabled="cargando || movimientosPage >= totalPages(movimientosTotal, MOVIMIENTOS_PAGE_SIZE)"
                @click="recargarMovimientos(movimientosPage + 1)"
              >
                Siguiente
              </BaseButton>
            </div>
          </div>
        </div>
      </ArmorPlate>
    </section>

    <!-- Modal vínculos XOR producto-insumo -->
    <div
      v-if="vinculoProducto"
      ref="vinculosModalRef"
      role="dialog"
      aria-modal="true"
      aria-labelledby="inv-vinculos-title"
      tabindex="-1"
      class="fixed inset-0 z-50 flex items-center justify-center bg-void-console/80 p-4"
      @keydown.escape.stop="cerrarVinculos"
    >
      <ArmorPlate hud class="max-h-[90dvh] w-full max-w-2xl space-y-4 overflow-y-auto">
        <div class="flex items-start justify-between gap-2">
          <div>
            <h2 id="inv-vinculos-title" class="font-display text-2xl font-extrabold uppercase text-bone-canvas">
              Insumos vinculados · {{ vinculoProducto.nombre }}
            </h2>
            <p class="font-body text-xs text-mist-dark">
              Regla XOR: EXACTO usa cantidad por unidad; VARIABLE usa rendimiento estimado.
            </p>
          </div>
          <BaseButton variant="outline" compact @click="cerrarVinculos">Cerrar</BaseButton>
        </div>

        <div
          v-if="vinculoError"
          role="alert"
          class="border border-alert-dark bg-void-console px-3 py-2 font-body text-xs font-semibold text-alert-dark"
        >
          {{ vinculoError }}
        </div>

        <p v-if="cargandoVinculos" class="font-body text-sm text-mist-dark">Cargando vínculos...</p>

        <div v-else class="space-y-3">
          <div
            v-for="(v, idx) in vinculos"
            :key="idx"
            class="grid gap-2 border border-cyan-signal/20 bg-void-console p-3 sm:grid-cols-4"
          >
            <select
              v-model.number="v.insumo_id"
              :aria-label="`Insumo vínculo ${idx + 1}`"
              class="h-11 w-full min-w-0 border border-mist-dark/35 bg-armor-plate px-2 font-body text-xs text-bone-canvas"
            >
              <option v-for="i in insumos" :key="i.id" :value="i.id">{{ i.nombre }} ({{ i.unidad }})</option>
            </select>
            <select
              :value="v.modo_consumo"
              :data-testid="`inv-vinculo-modo-${idx}`"
              :aria-label="`Modo consumo vínculo ${idx + 1}`"
              class="h-11 w-full min-w-0 border border-mist-dark/35 bg-armor-plate px-2 font-mono text-xs text-bone-canvas"
              @change="
                cambiarModoVinculo(
                  v,
                  ($event.target as HTMLSelectElement).value as ModoConsumoInsumo,
                )
              "
            >
              <option value="EXACTO">EXACTO</option>
              <option value="VARIABLE">VARIABLE</option>
            </select>
            <input
              v-if="v.modo_consumo === 'EXACTO'"
              v-model.number="v.cantidad_por_unidad"
              :data-testid="`inv-vinculo-cantidad-${idx}`"
              type="number"
              step="0.001"
              min="0.001"
              placeholder="Cant./unidad"
              class="h-11 w-full min-w-0 border border-mist-dark/35 bg-armor-plate px-2 font-mono text-xs tabular-nums text-bone-canvas"
            />
            <input
              v-else
              v-model.number="v.rendimiento_estimado"
              :data-testid="`inv-vinculo-rendimiento-${idx}`"
              type="number"
              step="0.01"
              min="0.01"
              placeholder="Rendimiento"
              class="h-11 w-full min-w-0 border border-mist-dark/35 bg-armor-plate px-2 font-mono text-xs tabular-nums text-bone-canvas"
            />
            <button
              type="button"
              class="inline-flex h-11 items-center justify-center border border-alert-dark/50 px-2 font-mono text-[11px] font-bold uppercase text-alert-dark"
              @click="eliminarVinculo(idx)"
            >
              Quitar
            </button>
          </div>

          <div class="flex flex-wrap justify-between gap-2 pt-2">
            <BaseButton variant="outline" compact :disabled="vinculoLoadError" @click="agregarVinculo">
              <Plus class="h-4 w-4" :stroke-width="2" aria-hidden="true" />
              <span>Agregar insumo</span>
            </BaseButton>
            <BaseButton
              variant="primary"
              data-testid="inv-save-insumos"
              :loading="guardandoVinculos"
              :disabled="cargandoVinculos || vinculoLoadError"
              @click="guardarVinculos"
            >
              Guardar vínculos
            </BaseButton>
          </div>
        </div>
      </ArmorPlate>
    </div>
  </div>
</template>
