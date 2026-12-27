import { apiRequest } from '@/shared/api/client'
import type { DatosBancariosResponse } from '@/shared/api/types'

export function getDatosBancarios(signal?: AbortSignal): Promise<DatosBancariosResponse> {
  return apiRequest<DatosBancariosResponse>('/api/v1/catalogo/datos-bancarios', { signal })
}
