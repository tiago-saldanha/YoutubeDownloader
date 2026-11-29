import { AudioLines, Download, History, LoaderCircle, Video, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Button, buttonVariants } from '@/components/ui/button'
import { Progress } from '@/components/ui/progress'
import { downloadHref, type Job, type JobState, type Manifest } from '@/lib/api'
import { cn } from '@/lib/utils'

const labels: Record<JobState, string> = {
  queued: 'Na fila',
  running: 'Processando',
  canceling: 'Cancelando',
  succeeded: 'Concluído',
  failed: 'Falhou',
  canceled: 'Cancelado',
}

const timestamp = new Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })
const pageSize = 12

type Props = {
  jobs: Job[]
  currentVideo?: Manifest
  connected: boolean
  loading: boolean
  historyError?: string
  retryHistory: () => void
  cancelingId?: string
  cancelError?: string
  onCancel: (id: string) => void
}

export function JobList({ jobs, currentVideo, connected, loading, historyError, retryHistory, cancelingId, cancelError, onCancel }: Props) {
  const [limit, setLimit] = useState(pageSize)
  const [, setExpiryTick] = useState(0)
  const now = Date.now()
  const nextExpiry = jobs.reduce((next, job) => {
    const expires = job.downloadExpiresAt ? Date.parse(job.downloadExpiresAt) : 0
    return expires > now ? Math.min(next, expires) : next
  }, Infinity)

  useEffect(() => {
    if (!Number.isFinite(nextExpiry)) return
    const timer = setTimeout(() => setExpiryTick(current => current + 1), Math.max(0, nextExpiry - Date.now()))
    return () => clearTimeout(timer)
  }, [nextExpiry])

  return (
    <section className="overflow-hidden rounded-2xl border border-border bg-card shadow-panel" aria-labelledby="queue-title">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border px-4 py-4 sm:px-5">
        <div className="flex items-center gap-2.5">
          <History aria-hidden="true" className="size-5 text-muted-foreground" />
          <h2 id="queue-title" className="text-lg font-bold tracking-tight">Meus downloads</h2>
        </div>
        <span className="inline-flex items-center gap-1.5 text-sm text-muted-foreground">
          <span aria-hidden="true" className={cn('size-2 rounded-full', connected ? 'bg-[#33835c]' : 'bg-[#b5752d]')} />
          {connected ? 'Ao vivo' : 'Atualização periódica'}
        </span>
      </div>

      {historyError && (
        <div role="alert" className="flex flex-wrap items-center justify-between gap-2 border-b border-border p-4 text-sm text-primary">
          {historyError}
          <Button variant="outline" size="sm" onClick={retryHistory}>Atualizar</Button>
        </div>
      )}
      {cancelError && <p role="alert" className="border-b border-border px-4 py-3 text-sm text-primary">{cancelError}</p>}
      {loading ? (
        <p role="status" className="flex items-center gap-2 p-5 text-sm text-muted-foreground"><LoaderCircle aria-hidden="true" className="size-4 animate-spin" /> Carregando…</p>
      ) : jobs.length === 0 ? (
        <div className="p-5 text-sm text-muted-foreground">
          {historyError ? 'O histórico está indisponível.' : 'Nenhum download nesta sessão.'}
        </div>
      ) : (
        <ul className="divide-y divide-border">
          {jobs.slice(0, limit).map(job => {
            const title = job.title || (currentVideo?.videoId === job.videoId ? currentVideo.title : job.videoId)
            const active = !job.finishedAt
            const available = job.downloadId !== null && !!job.downloadExpiresAt && Date.parse(job.downloadExpiresAt) > now

            return (
              <li key={job.id} className="flex items-start gap-3 p-4 sm:px-5">
                <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-muted text-muted-foreground">
                  {job.format === 'mp3' ? <AudioLines aria-hidden="true" className="size-4" /> : <Video aria-hidden="true" className="size-4" />}
                </span>
                <div className="min-w-0 flex-1">
                  <p className="truncate text-sm font-semibold" title={title}>{title}</p>
                  <p className="mt-1 text-sm text-muted-foreground">
                    {job.format.toUpperCase()}{job.height !== null ? ` · ${job.height}p` : ''} · {timestamp.format(Date.parse(job.createdAt))}
                  </p>
                  <p className={cn('mt-2 text-sm font-medium', job.state === 'failed' && 'text-primary')}>
                    {labels[job.state]}{job.state === 'running' ? ` · ${job.progress}%` : ''}
                  </p>
                  {active && <Progress value={job.progress} aria-label={`Progresso de ${title}`} className="mt-2" />}
                  {job.error && <p className="mt-1 text-sm text-muted-foreground">{jobError(job.error)}</p>}
                  {available && job.downloadExpiresAt && (
                    <p className="mt-1 text-sm text-muted-foreground">Disponível até {timestamp.format(Date.parse(job.downloadExpiresAt))}</p>
                  )}
                  {job.state === 'succeeded' && !available && <p className="mt-1 text-sm text-muted-foreground">Arquivo expirado</p>}
                </div>
                {available && job.downloadId ? (
                  <a
                    href={downloadHref(job.downloadId)}
                    className={buttonVariants({ size: 'sm', variant: 'outline' })}
                    aria-label={`Baixar ${title}`}
                  >
                    <Download aria-hidden="true" />
                    <span className="hidden sm:inline">Baixar</span>
                  </a>
                ) : active && (
                  <Button
                    size="sm"
                    variant="ghost"
                    aria-label={`Cancelar ${title}`}
                    disabled={job.state === 'canceling' || cancelingId === job.id}
                    onClick={() => onCancel(job.id)}
                  >
                    <X aria-hidden="true" />
                  </Button>
                )}
              </li>
            )
          })}
        </ul>
      )}
      {jobs.length > limit && (
        <div className="border-t border-border p-3 text-center">
          <Button variant="ghost" size="sm" onClick={() => setLimit(limit + pageSize)}>Mostrar mais</Button>
        </div>
      )}
    </section>
  )
}

function jobError(error: string) {
  if (error.includes('time limit')) return 'O tempo limite de processamento foi atingido.'
  if (error === 'JobStorageLimit') return 'O download excedeu o limite por download. Tente uma resolução menor.'
  if (error === 'ServerStorageUnavailable') return 'O servidor está sem espaço para este download. Tente novamente mais tarde.'
  if (error === 'SourceSizeChanged') return 'A faixa de origem excedeu o tamanho informado. Busque o vídeo novamente.'
  return 'Não foi possível concluir este download. Tente novamente.'
}
