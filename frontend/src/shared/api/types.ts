export interface ErrorEnvelope {
  code: string
  message: string
  details: Record<string, unknown> | null
}

export type RolUsuario = 'CLIENTE' | 'ADMIN'

export type EstadoTienda =
  | 'Abierta'
  | 'Fuera de horario (Solo pedidos)'
  | 'Cerrada / Modo consulta'

export type TipoPromoRemate = 'NX1' | 'N_POR_PRECIO'

export type DiaSemanaHabil = 1 | 2 | 3 | 4 | 5

export type EstadoPago =
  | 'PENDIENTE'
  | 'PAGADO'
  | 'FIADO'
  | 'CONDONADO_INCOBRABLE'
  | 'REVERTIDO'

export type MetodoSegundoFactor = 'TOTP' | 'CORREO'

export interface CategoriaPublica {
  id: number
  nombre: string
  orden: number
}

export interface RematePublico {
  precio_remate_centavos: number
  stock_remate_libre: number
  promo_tipo?: TipoPromoRemate | null
  promo_cantidad?: number | null
  promo_precio_total_centavos?: number | null
}

export interface ProductoPublico {
  id: number
  categoria_id: number
  nombre: string
  descripcion?: string | null
  imagen_url?: string | null
  precio_centavos: number
  stock_regular_libre: number
  elegible_puntos: boolean
  remate?: RematePublico | null
}

export interface CatalogoResponse {
  actualizado_en: string
  categorias: CategoriaPublica[]
  productos: ProductoPublico[]
}

export interface VentanaPublica {
  id: number
  dia_semana: DiaSemanaHabil
  nombre?: string
  hora_inicio: string
  hora_fin: string
  hora_corte: string
  cupo_restante?: number | null
  disponible: boolean
}

export interface HorarioDiaResumen {
  dia_semana: DiaSemanaHabil
  activo: boolean
  hora_apertura?: string | null
  hora_cierre?: string | null
  ventanas?: VentanaPublica[]
}

export interface EstadoTiendaResponse {
  estado: EstadoTienda
  punto_fijo: string
  pausa_activa: boolean
  dia_inhabil: boolean
  excepcion_viernes_activa: boolean
  actualizado_en: string
  horarios: HorarioDiaResumen[]
}

export interface DatosBancariosResponse {
  banco: string
  titular: string
  clabe_o_cuenta: string
  referencia_instruccion?: string | null
}

export interface UsuarioSesion {
  id: number
  username: string
  nombre?: string
  rol: RolUsuario
  correo_verificado: boolean
  totp_activo: boolean
}

export interface LoginResponse {
  requiere_segundo_factor: boolean
  metodo?: MetodoSegundoFactor | null
  requiere_cambio_password: boolean
  enrolar_totp?: boolean
  usuario?: UsuarioSesion | null
}

export interface AdeudoFiadoResumen {
  pago_id: number
  orden_id: number
  codigo_corto: string
  fecha: string
  monto_centavos: number
  estado_pago: EstadoPago
}

export interface PerfilResponse {
  usuario: UsuarioSesion
  email: string
  telefono: string
  strikes_compras: number
  strikes_apartados_pedidos: number
  bloqueo_compras: boolean
  bloqueo_apartados_pedidos: boolean
  progreso_rehab_compras?: number
  progreso_rehab_apartados?: number
  fiado_activo: boolean
  limite_fiado_centavos: number
  adeudo_fiado_centavos: number
  margen_fiado_centavos?: number
  adeudos_fiados?: AdeudoFiadoResumen[]
  puntos_actuales: number
}

export interface CsrfResponse {
  token: string
}
