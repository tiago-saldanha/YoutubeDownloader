import { useMutation, useQuery } from '@tanstack/react-query'
import { Clapperboard, Download, Github, Link2, LoaderCircle, Search, TriangleAlert } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { ThemeToggle } from '@/components/theme-toggle'
import { JobList } from '@/components/job-list'
import { VideoOptions } from '@/components/video-options'
import { Button, buttonVariants } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { useJobs } from '@/hooks/use-jobs'
import { findVideo, openSession, type DownloadOption } from '@/lib/api'

export function App() {
  const [url, setUrl] = useState('')
  const [option, setOption] = useState<DownloadOption>()
  const session = useQuery({ queryKey: ['session'], queryFn: openSession, staleTime: Infinity })
  const downloads = useJobs(session.isSuccess)
  const lookup = useMutation({
    mutationFn: findVideo,
    onSuccess: manifest => setOption(manifest.options[0]),
  })
  const video = lookup.data

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (lookup.isPending || !url.trim()) return
    setOption(undefined)
    downloads.create.reset()
    lookup.mutate(url.trim())
  }

  return (
    <div className="min-h-dvh">
      <header className="border-b border-border bg-card">
        <div className="mx-auto flex min-h-17 max-w-7xl items-center justify-between gap-3 px-4 sm:px-8">
          <a href="/" className="inline-flex items-center gap-2.5 text-base font-bold tracking-tight sm:text-lg">
            <span className="grid size-9 place-items-center rounded-xl bg-primary text-primary-foreground">
              <Download aria-hidden="true" className="size-5" />
            </span>
            YoutubeDownloader
          </a>
          <div className="flex items-center gap-1">
            <ThemeToggle />
            <a
              href="https://github.com/tiago-saldanha/YoutubeDownloader"
              target="_blank"
              rel="noreferrer"
              className={buttonVariants({ variant: 'ghost', size: 'sm' })}
              aria-label="Repositório no GitHub"
            >
              <Github aria-hidden="true" />
              <span className="hidden sm:inline">GitHub</span>
            </a>
          </div>
        </div>
      </header>

      <main className="mx-auto max-w-7xl px-4 py-9 sm:px-8 sm:py-14">
        <div className="mb-7 max-w-2xl sm:mb-9">
          <h1 className="text-4xl font-bold leading-[1.04] tracking-[-0.055em] sm:text-6xl">Baixe vídeos do YouTube</h1>
          <p className="mt-3 max-w-xl text-base leading-relaxed text-muted-foreground sm:text-lg">
            Escolha o formato e a resolução ou salve só o áudio em MP3.
          </p>
        </div>

        <div className="grid items-start gap-5 lg:grid-cols-[minmax(0,1.45fr)_minmax(320px,1fr)] lg:gap-6">
          <section className="space-y-4" aria-label="Preparar download">
            <form onSubmit={search} className="rounded-2xl border border-border bg-card p-4 shadow-panel sm:p-5">
              <label htmlFor="video-url" className="mb-2 block text-sm font-semibold">Link do vídeo</label>
              <div className="flex flex-col gap-2 sm:flex-row">
                <div className="relative min-w-0 flex-1">
                  <Link2 aria-hidden="true" className="pointer-events-none absolute left-3 top-3 size-5 text-muted-foreground" />
                  <Input
                    id="video-url"
                    type="url"
                    inputMode="url"
                    placeholder="https://www.youtube.com/watch?v=…"
                    value={url}
                    onChange={event => setUrl(event.target.value)}
                    required
                    className="pl-10"
                  />
                </div>
                <Button type="submit" disabled={!session.isSuccess || lookup.isPending} className="sm:min-w-28">
                  {lookup.isPending ? <LoaderCircle aria-hidden="true" className="animate-spin" /> : <Search aria-hidden="true" />}
                  {lookup.isPending ? 'Buscando…' : 'Buscar'}
                </Button>
              </div>
              {session.isError && (
                <div role="alert" className="mt-3 flex flex-wrap items-center gap-2 text-sm text-primary">
                  {session.error.message}
                  <Button type="button" variant="outline" size="sm" onClick={() => void session.refetch()}>Tentar novamente</Button>
                </div>
              )}
              {lookup.isError && <p role="alert" className="mt-3 flex items-center gap-2 text-sm text-primary"><TriangleAlert aria-hidden="true" className="size-4 shrink-0" />{lookup.error.message}</p>}
            </form>

            {video ? (
              <VideoOptions
                key={video.videoId}
                video={video}
                option={option}
                onOption={setOption}
                busy={downloads.create.isPending}
                notice={downloads.create.isSuccess ? 'Download adicionado à fila.' : undefined}
                error={downloads.create.error?.message}
                onDownload={() => {
                  if (option) downloads.create.mutate({ videoId: video.videoId, format: option.format, height: option.height })
                }}
              />
            ) : (
              <div className="grid min-h-52 place-items-center rounded-2xl border border-dashed border-border bg-card/60 p-6 text-center">
                <div>
                  <span className="mx-auto mb-3 grid size-11 place-items-center rounded-xl bg-muted text-muted-foreground">
                    <Clapperboard aria-hidden="true" className="size-5" />
                  </span>
                  <p className="font-semibold">Nenhum vídeo carregado</p>
                  <p className="mt-1 text-sm text-muted-foreground">A prévia e os formatos aparecem após a busca.</p>
                </div>
              </div>
            )}
          </section>

          <JobList
            jobs={downloads.jobs}
            currentVideo={video}
            connected={downloads.connected}
            loading={session.isPending || downloads.loading}
            historyError={downloads.historyError?.message}
            retryHistory={downloads.retryHistory}
            cancelingId={downloads.cancel.isPending ? downloads.cancel.variables : undefined}
            cancelError={downloads.cancel.error?.message}
            onCancel={id => downloads.cancel.mutate(id)}
          />
        </div>
      </main>
    </div>
  )
}
