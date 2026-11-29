export type Format = 'mp4' | 'webm' | 'mkv' | 'mp3'
export type DownloadOption = {
  format: Format
  height: number | null
  qualityLabel: string | null
  estimatedInputSize: number
  exceedsStorageLimit: boolean
}
export type Manifest = { videoId: string; title: string; thumbnailUrl: string; options: DownloadOption[] }
export type JobState = 'queued' | 'running' | 'canceling' | 'succeeded' | 'failed' | 'canceled'
export type Job = {
  id: string
  videoId: string
  title: string | null
  format: Format
  height: number | null
  state: JobState
  progress: number
  createdAt: string
  finishedAt: string | null
  downloadId: string | null
  downloadExpiresAt: string | null
  error: string | null
  revision: number
}

const errors: Record<number, string> = {
  400: 'Confira os dados informados e tente novamente.',
  401: 'Sua sessão expirou. Recarregue a página para continuar.',
  404: 'Este download não está mais disponível nesta sessão.',
  429: 'Você já tem o número máximo de downloads ativos.',
  502: 'Não foi possível consultar este vídeo no YouTube.',
  503: 'A fila está cheia. Tente novamente em instantes.',
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, init)
  } catch (error) {
    if (init?.signal?.aborted) throw error
    throw new Error('Não foi possível conectar ao servidor.')
  }

  if (!response.ok) throw new Error(errors[response.status] ?? 'O servidor encontrou um erro. Tente novamente.')
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

function postJson<T>(path: string, body: unknown) {
  return request<T>(path, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) })
}

export async function openSession() {
  await postJson<void>('/api/session', {})
  return true
}
export const findVideo = (url: string) => postJson<Manifest>('/api/manifest', { url })
export const listJobs = (signal: AbortSignal) => request<Job[]>('/api/jobs', { signal })
export const createJob = ({ videoId, format, height }: { videoId: string; format: Format; height: number | null }) =>
  postJson<Job>('/api/jobs', { videoId, format, height })
export const cancelJob = (id: string) => request<Job>(`/api/jobs/${id}`, { method: 'DELETE' })
export const downloadHref = (id: string) => `/api/download/${id}`
