import { Download, Headphones, LoaderCircle, Video } from 'lucide-react'
import { Button } from '@/components/ui/button'
import type { DownloadOption, Manifest } from '@/lib/api'
import { cn } from '@/lib/utils'

const size = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 1 })

type Props = {
  video: Manifest
  option?: DownloadOption
  onOption: (value: DownloadOption) => void
  onDownload: () => void
  busy: boolean
  notice?: string
  error?: string
}

export function VideoOptions({ video, option, onOption, onDownload, busy, notice, error }: Props) {
  const formats = [...new Set(video.options.map(entry => entry.format))]
  const heights = video.options.filter(entry => entry.format === option?.format && entry.height !== null)

  return (
    <article className="overflow-hidden rounded-2xl border border-border bg-card shadow-panel">
      <div className="flex flex-col gap-4 border-b border-border p-4 sm:flex-row sm:p-5">
        <img
          src={video.thumbnailUrl}
          alt=""
          referrerPolicy="no-referrer"
          className="aspect-video w-full rounded-xl bg-muted object-cover sm:w-43 sm:shrink-0"
        />
        <div className="min-w-0 sm:self-center">
          <p className="mb-1 text-sm font-medium text-muted-foreground">Vídeo encontrado</p>
          <h2 className="wrap-break-word text-xl font-bold leading-tight tracking-tight">{video.title}</h2>
        </div>
      </div>

      {formats.length > 0 && option ? (
        <div className="space-y-5 p-4 sm:p-5">
          <fieldset>
            <legend className="mb-2 text-sm font-semibold">Formato</legend>
            <div className="flex flex-wrap gap-2">
              {formats.map(format => (
                <button
                  type="button"
                  aria-pressed={option.format === format}
                  key={format}
                  onClick={() => {
                    const next = video.options.find(entry => entry.format === format)
                    if (next && option.format !== format) onOption(next)
                  }}
                  className={pill(option.format === format)}
                >
                  {format === 'mp3' ? <Headphones aria-hidden="true" className="size-4" /> : <Video aria-hidden="true" className="size-4" />}
                  {format === 'mp3' ? 'Áudio MP3' : format.toUpperCase()}
                </button>
              ))}
            </div>
          </fieldset>
          {heights.length > 0 && (
            <fieldset>
              <legend className="mb-2 text-sm font-semibold">Resolução</legend>
              <div className="flex flex-wrap gap-2">
                {heights.map(entry => (
                  <button
                    type="button"
                    key={entry.height}
                    aria-pressed={option.height === entry.height}
                    onClick={() => onOption(entry)}
                    className={pill(option.height === entry.height)}
                  >
                    {entry.qualityLabel ?? `${entry.height}p`}
                  </button>
                ))}
              </div>
            </fieldset>
          )}
          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border pt-4">
            <div>
              <p className="text-sm font-semibold">~{size.format(option.estimatedInputSize)} MB</p>
              <p className="text-sm text-muted-foreground">Tamanho das faixas de origem</p>
            </div>
            <Button type="button" onClick={onDownload} disabled={busy || option.exceedsStorageLimit}>
              {busy ? <LoaderCircle aria-hidden="true" className="animate-spin" /> : <Download aria-hidden="true" />}
              Iniciar download
            </Button>
          </div>
          {option.exceedsStorageLimit && (
            <p role="status" className="text-sm font-medium text-primary">
              As faixas desta opção já excedem o limite por download. Escolha uma resolução menor ou outro formato.
            </p>
          )}
          {notice && <p role="status" className="text-sm font-medium text-[#276549]">{notice}</p>}
          {error && <p role="alert" className="text-sm font-medium text-primary">{error}</p>}
        </div>
      ) : (
        <p className="p-5 text-sm text-muted-foreground">Nenhum formato compatível está disponível para este vídeo.</p>
      )}
    </article>
  )
}

function pill(selected: boolean) {
  return cn(
    'inline-flex min-h-10 items-center gap-2 rounded-lg border px-3 text-sm font-semibold focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary',
    selected ? 'border-primary bg-[#fff0ee] text-primary' : 'border-border bg-card hover:bg-muted',
  )
}
