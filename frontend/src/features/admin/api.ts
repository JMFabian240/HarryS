import { apiRequest } from '@/shared/api/client'
import type { DiaSemanaHabil, EstadoPago, EstadoTienda, RolUsuario } from '@/shared/api/types'
import { buildQueryString } from './helpers'

// --- Common ---
export interface PaginacionMeta {
  total: number
  page: number
  page_size: number
}

export interface PaginadoResponse<T> extends PaginacionMeta {
  items: T[]
}

export interface MensajeGenericoResponse {
  message: string
}

// --- Enums (OpenAPI enums.yaml) ---
export type MetodoPago = 'EFECTIVO' | 'TARJETA_TERMINAL' | 'TRANSFERENCIA'
export type TipoCobro = 'CONTADO' | 'FIADO'
export type ModalidadOrden = 'COMPRA' | 'APARTADO' | 'PEDIDO' | 'VENTA_DIRECTA'
export type EstadoOrden =
  | 'CONFIRMADA'
  | 'ENTREGADA'
  | 'CANCELADA_CLIENTE'
  | 'CANCELADA_ADMIN'
  | 'REEMPLAZADA'
  | 'EXPIRADA'
  | 'ANULADA'
export type TipoEntradaSurtido = 'PAQUETE' | 'MIX'
export type TipoBajaInventario = 'BAJA_MERMA' | 'BAJA_AUTOCONSUMO'
export type TipoMovimientoInventario =
  | 'ENTRADA_PAQUETE'
  | 'ENTRADA_MIX'
  | 'PREPARACION_DIA'
  | 'RESERVA'
  | 'LIBERACION'
  | 'VENTA'
  | 'CANJE'
  | 'BAJA_MERMA'
  | 'BAJA_AUTOCONSUMO'
  | 'AJUSTE_FISICO'
  | 'DEVOLUCION'
export type SubStock = 'REGULAR' | 'REMATE' | 'INSUMO'
export type ModoConsumoInsumo = 'EXACTO' | 'VARIABLE'
export type EstadoSolicitudArco = 'PENDIENTE' | 'APROBADA' | 'RECHAZADA'
export type TipoSolicitudArco = 'ACCESO' | 'RECTIFICACION' | 'CANCELACION' | 'OPOSICION'
export type DecisionArco = 'APROBAR' | 'RECHAZAR'
export type PrioridadCorreo = 'P1' | 'P2'
export type EstadoCorreoOutbox = 'PENDIENTE' | 'ENVIADO' | 'FALLIDO' | 'EXPIRADO'

// --- Ventas Directas (admin-ventas-directas.yaml + orders.yaml) ---
export interface LineaOrdenInput {
  producto_id: number
  cantidad: number
  es_remate: boolean
}

export interface CrearVentaDirectaRequest {
  cliente_id: number | null
  items: LineaOrdenInput[]
  tipo: 'CONTADO'
  metodo_pago: MetodoPago
}

export interface OrdenLineaResumen {
  producto_id: number
  producto_entregado_id?: number | null
  nombre_producto: string
  cantidad: number
  es_remate: boolean
  precio_unitario_congelado_centavos: number
  promocion_aplicada?: string | null
  subtotal_centavos: number
}

export interface OrdenClienteItem {
  orden_id: number
  codigo_corto: string
  fecha: string
  fecha_entrega: string
  ventana_id?: number | null
  modalidad: ModalidadOrden
  estado: EstadoOrden
  estado_pago: EstadoPago
  total_centavos: number
  puntos_acreditados?: number
  reprogramada?: boolean
  reasignada?: boolean
  orden_origen_id?: number | null
  gracia_hasta?: string | null
  lineas: OrdenLineaResumen[]
}

export interface MotivoRequest {
  motivo: string
}

export function registrarVentaDirecta(
  payload: CrearVentaDirectaRequest,
  idempotencyKey: string,
): Promise<OrdenClienteItem> {
  return apiRequest<OrdenClienteItem>('/api/v1/admin/ventas-directas', {
    method: 'POST',
    body: payload,
    idempotencyKey,
  })
}

export function anularVentaDirecta(
  ordenId: number,
  payload: MotivoRequest,
): Promise<OrdenClienteItem> {
  return apiRequest<OrdenClienteItem>(`/api/v1/admin/ventas-directas/${ordenId}/anular`, {
    method: 'POST',
    body: payload,
  })
}

// --- Inventario (admin-inventario.yaml) ---
export interface CategoriaAdminItem {
  id: number
  nombre: string
  orden: number
  activa: boolean
}

export interface CategoriaAdminRequest {
  nombre: string
  orden: number
}

export interface CategoriaAdminPatchRequest {
  nombre?: string
  orden?: number
  activa?: boolean
}

export interface ProductoAdminItem {
  id: number
  categoria_id: number
  nombre: string
  descripcion?: string | null
  imagen_url?: string | null
  precio_centavos: number
  costo_promedio_centavos: number
  stock_fisico: number
  stock_reservado: number
  stock_libre: number
  stock_remate_fisico?: number
  stock_remate_reservado?: number
  es_del_dia: boolean
  permite_pedidos_demanda: boolean
  tope_demanda_diario?: number | null
  elegible_puntos: boolean
  umbral_stock_bajo: number
  activo: boolean
}

export interface ProductoAdminRequest {
  categoria_id: number
  nombre: string
  descripcion?: string | null
  precio_centavos: number
  es_del_dia: boolean
  permite_pedidos_demanda: boolean
  tope_demanda_diario?: number | null
  elegible_puntos: boolean
  umbral_stock_bajo: number
}

export interface ProductoAdminPatchRequest {
  categoria_id?: number
  nombre?: string
  descripcion?: string | null
  precio_centavos?: number
  es_del_dia?: boolean
  permite_pedidos_demanda?: boolean
  tope_demanda_diario?: number | null
  elegible_puntos?: boolean
  umbral_stock_bajo?: number
  activo?: boolean
}

export interface InsumoAdminItem {
  id: number
  nombre: string
  unidad: string
  es_consumible_menor: boolean
  stock_fisico: number
  costo_promedio_centavos: number
  umbral_stock_bajo: number
  activo: boolean
}

export interface InsumoAdminRequest {
  nombre: string
  unidad: string
  es_consumible_menor: boolean
  umbral_stock_bajo: number
}

export interface InsumoAdminPatchRequest {
  nombre?: string
  unidad?: string
  es_consumible_menor?: boolean
  umbral_stock_bajo?: number
  activo?: boolean
}

export interface ProductoInsumoVinculoItem {
  insumo_id: number
  modo_consumo: ModoConsumoInsumo
  cantidad_por_unidad: number | null
  rendimiento_estimado: number | null
}

export interface EntradaSurtidoLineaRequest {
  producto_id?: number | null
  insumo_id?: number | null
  cantidad: number
  costo_asignado_centavos?: number | null
}

export interface EntradaSurtidoRequest {
  tipo: TipoEntradaSurtido
  costo_total_centavos: number
  items: EntradaSurtidoLineaRequest[]
}

export interface PreparacionDiaRequest {
  producto_id: number
  cantidad: number
  costo_unitario_centavos?: number | null
}

export interface PreparacionDiaResponse {
  producto_id: number
  stock_fisico: number
  costo_promedio_centavos: number
  costo_sugerido_centavos: number
  reservadas_bajo_demanda: number
  advertencias_insumos: string[]
}

export interface AjusteFisicoRequest {
  producto_id?: number | null
  insumo_id?: number | null
  existencia_contada: number
  motivo: string
}

export interface AjusteFisicoResponse {
  movimiento_id: number
  advertencias: string[]
}

export interface BajaInventarioRequest {
  tipo: TipoBajaInventario
  producto_id?: number | null
  insumo_id?: number | null
  cantidad: number
  motivo: string
}

export interface MovimientoInventarioItem {
  id: number
  tipo: TipoMovimientoInventario
  sub_stock: SubStock
  producto_id?: number | null
  insumo_id?: number | null
  cantidad_delta: number
  costo_unitario_centavos: number
  motivo?: string | null
  creado_en: string
}

export interface AlertaStockItem {
  entidad: 'PRODUCTO' | 'INSUMO'
  id: number
  nombre: string
  stock_actual: number
  umbral_stock_bajo: number
}

export function listarCategoriasAdmin(): Promise<CategoriaAdminItem[]> {
  return apiRequest<CategoriaAdminItem[]>('/api/v1/admin/inventario/categorias')
}

export function crearCategoria(payload: CategoriaAdminRequest): Promise<CategoriaAdminItem> {
  return apiRequest<CategoriaAdminItem>('/api/v1/admin/inventario/categorias', {
    method: 'POST',
    body: payload,
  })
}

export function actualizarCategoria(
  categoriaId: number,
  payload: CategoriaAdminPatchRequest,
): Promise<CategoriaAdminItem> {
  return apiRequest<CategoriaAdminItem>(`/api/v1/admin/inventario/categorias/${categoriaId}`, {
    method: 'PATCH',
    body: payload,
  })
}

export function listarProductosAdmin(params: {
  page?: number
  page_size?: number
  categoria_id?: number | null
  solo_activos?: boolean | null
} = {}): Promise<PaginadoResponse<ProductoAdminItem>> {
  const qs = buildQueryString(params)
  return apiRequest<PaginadoResponse<ProductoAdminItem>>(`/api/v1/admin/inventario/productos${qs}`)
}

export function crearProducto(payload: ProductoAdminRequest): Promise<ProductoAdminItem> {
  return apiRequest<ProductoAdminItem>('/api/v1/admin/inventario/productos', {
    method: 'POST',
    body: payload,
  })
}

export function actualizarProducto(
  productoId: number,
  payload: ProductoAdminPatchRequest,
): Promise<ProductoAdminItem> {
  return apiRequest<ProductoAdminItem>(`/api/v1/admin/inventario/productos/${productoId}`, {
    method: 'PATCH',
    body: payload,
  })
}

export function subirImagenProducto(
  productoId: number,
  archivo: File,
): Promise<{ imagen_url: string }> {
  const formData = new FormData()
  formData.append('archivo', archivo)
  return apiRequest<{ imagen_url: string }>(`/api/v1/admin/inventario/productos/${productoId}/imagen`, {
    method: 'PUT',
    body: formData,
  })
}

export function listarInsumosAdmin(): Promise<InsumoAdminItem[]> {
  return apiRequest<InsumoAdminItem[]>('/api/v1/admin/inventario/insumos')
}

export function crearInsumo(payload: InsumoAdminRequest): Promise<InsumoAdminItem> {
  return apiRequest<InsumoAdminItem>('/api/v1/admin/inventario/insumos', {
    method: 'POST',
    body: payload,
  })
}

export function actualizarInsumo(
  insumoId: number,
  payload: InsumoAdminPatchRequest,
): Promise<InsumoAdminItem> {
  return apiRequest<InsumoAdminItem>(`/api/v1/admin/inventario/insumos/${insumoId}`, {
    method: 'PATCH',
    body: payload,
  })
}

export function listarVinculosInsumosProducto(
  productoId: number,
): Promise<ProductoInsumoVinculoItem[]> {
  return apiRequest<ProductoInsumoVinculoItem[]>(
    `/api/v1/admin/inventario/productos/${productoId}/insumos`,
  )
}

export function reemplazarVinculosInsumosProducto(
  productoId: number,
  vinculos: ProductoInsumoVinculoItem[],
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>(
    `/api/v1/admin/inventario/productos/${productoId}/insumos`,
    {
      method: 'PUT',
      body: vinculos,
    },
  )
}

export function registrarEntradaSurtido(
  payload: EntradaSurtidoRequest,
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/admin/inventario/entradas', {
    method: 'POST',
    body: payload,
  })
}

export function registrarPreparacionDia(
  payload: PreparacionDiaRequest,
): Promise<PreparacionDiaResponse> {
  return apiRequest<PreparacionDiaResponse>('/api/v1/admin/inventario/preparaciones', {
    method: 'POST',
    body: payload,
  })
}

export function registrarAjusteFisico(
  payload: AjusteFisicoRequest,
): Promise<AjusteFisicoResponse> {
  return apiRequest<AjusteFisicoResponse>('/api/v1/admin/inventario/ajustes', {
    method: 'POST',
    body: payload,
  })
}

export function registrarBajaInventario(
  payload: BajaInventarioRequest,
): Promise<MovimientoInventarioItem> {
  return apiRequest<MovimientoInventarioItem>('/api/v1/admin/inventario/bajas', {
    method: 'POST',
    body: payload,
  })
}

export function listarAlertasStockBajo(): Promise<AlertaStockItem[]> {
  return apiRequest<AlertaStockItem[]>('/api/v1/admin/inventario/alertas-stock')
}

export function listarMovimientosInventario(params: {
  page?: number
  page_size?: number
  producto_id?: number | null
  insumo_id?: number | null
  tipo?: TipoMovimientoInventario | ''
} = {}): Promise<PaginadoResponse<MovimientoInventarioItem>> {
  const qs = buildQueryString(params)
  return apiRequest<PaginadoResponse<MovimientoInventarioItem>>(
    `/api/v1/admin/inventario/movimientos${qs}`,
  )
}

// --- Horarios (admin-horarios.yaml) ---
export interface VentanaAdminConfig {
  id?: number | null
  nombre: string
  hora_inicio: string
  hora_fin: string
  corte_minutos_previo: number
  cupo_maximo?: number | null
  activa: boolean
}

export interface DiaHorarioAdminConfig {
  dia_semana: DiaSemanaHabil
  activo: boolean
  hora_apertura?: string | null
  hora_cierre?: string | null
  ventanas: VentanaAdminConfig[]
}

export interface AgendaAdminResponse {
  estado_actual: EstadoTienda
  pausa_emergencia_activa: boolean
  pausa_motivo?: string | null
  excepcion_viernes_activa: boolean
  dias: DiaHorarioAdminConfig[]
}

export interface HorarioSemanaUpdateRequest {
  excepcion_viernes_activa: boolean
  dias: DiaHorarioAdminConfig[]
}

export function getHorariosAdmin(): Promise<AgendaAdminResponse> {
  return apiRequest<AgendaAdminResponse>('/api/v1/admin/horarios')
}

export function actualizarHorariosSemana(
  payload: HorarioSemanaUpdateRequest,
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>('/api/v1/admin/horarios/semana', {
    method: 'PUT',
    body: payload,
  })
}

// --- Configuración (admin-configuracion.yaml) ---
export interface ConfiguracionSistemaDto {
  punto_fijo: string
  banco: string
  titular: string
  clabe_o_cuenta: string
  referencia_instruccion: string
  corte_minutos_default: number
  limite_cancelacion_min: number
  gracia_cancelacion_min: number
  expiracion_ventana_min: number
  expiracion_horas: number
  depuracion_cuentas_horas: number
  excepcion_viernes_activa: boolean
  max_unidades_por_producto_app: number
  max_ordenes_activas_cliente: number
  max_canjes_activos_cliente: number
  max_dias_reprogramacion: number
  limite_strikes: number
  meta_rehabilitacion_strikes: number
  fiado_general_activo: boolean
  limite_fiado_general_centavos: number
  tasa_centavos_por_punto: number
  depuracion_correos_dias: number
}

export type ConfiguracionSistemaPatchRequest = Partial<ConfiguracionSistemaDto>

export function getConfiguracionSistema(): Promise<ConfiguracionSistemaDto> {
  return apiRequest<ConfiguracionSistemaDto>('/api/v1/admin/configuracion')
}

export function actualizarConfiguracionSistema(
  patch: ConfiguracionSistemaPatchRequest,
): Promise<ConfiguracionSistemaDto> {
  return apiRequest<ConfiguracionSistemaDto>('/api/v1/admin/configuracion', {
    method: 'PATCH',
    headers: { 'Content-Type': 'application/merge-patch+json' },
    body: patch,
  })
}

export function restablecerConfiguracionSistema(): Promise<ConfiguracionSistemaDto> {
  return apiRequest<ConfiguracionSistemaDto>('/api/v1/admin/configuracion/restablecer', {
    method: 'POST',
  })
}

// --- Cuentas y ARCO (admin-cuentas.yaml) ---
export interface CuentaAdminItem {
  cuenta_id: number
  usuario_id: number
  cliente_id: number | null
  username: string
  nombre: string
  email: string
  telefono?: string | null
  rol: RolUsuario
  correo_verificado: boolean
  verificacion_expira_en?: string | null
  totp_activo: boolean
  activo: boolean
  strikes_compras: number
  strikes_apartados_pedidos: number
  bloqueo_compras: boolean
  bloqueo_apartados_pedidos: boolean
  adeudo_fiado_centavos: number
  puntos_disponibles: number
}

export interface RecuperacionManualAdminRequest {
  identidad_verificada_presencial: true
  motivo: string
  codigo_totp_admin: string
}

export interface RestablecerPasswordResponse {
  password_temporal: string
  debe_cambiar_password: true
}

export interface SolicitudArcoItem {
  id: number
  cliente_id: number
  tipo: TipoSolicitudArco
  estado: EstadoSolicitudArco
  motivo?: string | null
  tiene_strikes_activos?: boolean
  creado_en: string
  atendida_por_admin_en?: string | null
}

export interface ResolverArcoRequest {
  decision: DecisionArco
  motivo: string
}

export function listarCuentasAdmin(params: {
  page?: number
  page_size?: number
  solo_pendientes?: boolean | null
  q?: string
} = {}): Promise<PaginadoResponse<CuentaAdminItem>> {
  const qs = buildQueryString(params)
  return apiRequest<PaginadoResponse<CuentaAdminItem>>(`/api/v1/admin/cuentas${qs}`)
}

export function corregirCorreoCuentaPendienteAdmin(
  cuentaId: number,
  nuevoEmail: string,
): Promise<MensajeGenericoResponse> {
  return apiRequest<MensajeGenericoResponse>(`/api/v1/admin/cuentas/${cuentaId}/corregir-correo`, {
    method: 'PATCH',
    body: { nuevo_email: nuevoEmail },
  })
}

export function depurarCuentaPendienteAdmin(cuentaId: number): Promise<void> {
  return apiRequest<void>(`/api/v1/admin/cuentas/${cuentaId}/pendiente`, {
    method: 'DELETE',
  })
}

export function restablecerPasswordManualAdmin(
  cuentaId: number,
  payload: RecuperacionManualAdminRequest,
): Promise<RestablecerPasswordResponse> {
  return apiRequest<RestablecerPasswordResponse>(
    `/api/v1/admin/cuentas/${cuentaId}/restablecer-password`,
    {
      method: 'POST',
      body: payload,
    },
  )
}

export function reiniciarTotpClienteAdmin(
  cuentaId: number,
  payload: RecuperacionManualAdminRequest,
): Promise<void> {
  return apiRequest<void>(`/api/v1/admin/cuentas/${cuentaId}/reiniciar-totp`, {
    method: 'POST',
    body: payload,
  })
}

export function listarSolicitudesArco(params: {
  page?: number
  page_size?: number
  estado?: EstadoSolicitudArco | ''
} = {}): Promise<PaginadoResponse<SolicitudArcoItem>> {
  const qs = buildQueryString(params)
  return apiRequest<PaginadoResponse<SolicitudArcoItem>>(`/api/v1/admin/cuentas/arco${qs}`)
}

export function resolverSolicitudArco(
  solicitudId: number,
  payload: ResolverArcoRequest,
): Promise<SolicitudArcoItem> {
  return apiRequest<SolicitudArcoItem>(`/api/v1/admin/cuentas/arco/${solicitudId}/resolver`, {
    method: 'POST',
    body: payload,
  })
}

// --- Reportes / Finanzas (admin-reportes.yaml) ---
export interface ResumenDiarioResponse {
  fecha: string
  total_recaudado_centavos: number
  efectivo_centavos: number
  tarjeta_terminal_centavos: number
  transferencia_centavos: number
  fiado_por_cobrar_centavos: number
  ordenes_entregadas: number
  anulaciones: number
}

export interface ReportePeriodoResponse {
  desde: string
  hasta: string
  total_recaudado_centavos: number
  cogs_centavos: number
  costo_recompensas_canjeadas_centavos: number
  perdida_incobrables_centavos: number
  ganancia_neta_centavos: number
  perdida_merma_informativa_centavos: number
  autoconsumo_informativo_centavos: number
}

export interface RankingRotacionItem {
  producto_id: number
  nombre: string
  unidades_vendidas: number
  ingresos_centavos: number
}

export interface RegistroAuditoriaItem {
  id: number
  actor_id?: number | null
  actor_sistema?: string | null
  accion: string
  entidad: string
  entidad_id?: number | null
  motivo?: string | null
  creado_en: string
}

export function getResumenDiario(fecha: string): Promise<ResumenDiarioResponse> {
  return apiRequest<ResumenDiarioResponse>(
    `/api/v1/admin/reportes/diario${buildQueryString({ fecha })}`,
  )
}

export function getReportePeriodo(desde: string, hasta: string): Promise<ReportePeriodoResponse> {
  return apiRequest<ReportePeriodoResponse>(
    `/api/v1/admin/reportes/periodo${buildQueryString({ desde, hasta })}`,
  )
}

export function getRankingRotacion(
  desde: string,
  hasta: string,
  orden: 'desc' | 'asc' = 'desc',
): Promise<RankingRotacionItem[]> {
  return apiRequest<RankingRotacionItem[]>(
    `/api/v1/admin/reportes/rotacion${buildQueryString({ desde, hasta, orden })}`,
  )
}

export function listarBitacoraAuditoria(params: {
  page?: number
  page_size?: number
  desde?: string
  hasta?: string
  accion?: string
  actor_id?: number | null
  sort_by?: 'creado_en' | 'accion' | 'entidad'
  sort_dir?: 'desc' | 'asc'
} = {}): Promise<PaginadoResponse<RegistroAuditoriaItem>> {
  const qs = buildQueryString(params)
  return apiRequest<PaginadoResponse<RegistroAuditoriaItem>>(
    `/api/v1/admin/reportes/auditoria${qs}`,
  )
}

// --- Avisos / Outbox (admin-avisos.yaml) ---
export interface EmailProveedorUsoResumen {
  proveedor: string
  enviados_hoy: number
  limite_diario: number
  enviados_mes: number
  limite_mensual: number
  cuota_agotada_hasta?: string | null
}

export interface EmailOutboxItem {
  id: number
  plantilla: string
  prioridad: PrioridadCorreo
  estado: EstadoCorreoOutbox
  intentos: number
  ultimo_error?: string | null
  creado_en: string
  enviado_en?: string | null
}

export interface OutboxAdminResponse extends PaginadoResponse<EmailOutboxItem> {
  proveedores: EmailProveedorUsoResumen[]
}

export function listarEstadoOutbox(params: {
  page?: number
  page_size?: number
  estado?: EstadoCorreoOutbox | ''
  prioridad?: PrioridadCorreo | ''
} = {}): Promise<OutboxAdminResponse> {
  const qs = buildQueryString(params)
  return apiRequest<OutboxAdminResponse>(`/api/v1/admin/avisos/outbox${qs}`)
}
