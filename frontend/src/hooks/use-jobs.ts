import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { cancelJob, createJob, listJobs, type Job } from '@/lib/api'

const jobsKey = ['jobs'] as const
const retention = 24 * 60 * 60 * 1000

type LiveUpdate = { job: Job; sequence: number }

export function useJobs(sessionReady: boolean) {
  const client = useQueryClient()
  const [connected, setConnected] = useState(false)
  const [updates, setUpdates] = useState<Record<string, LiveUpdate>>({})
  const sequence = useRef(0)
  const list = useQuery({
    queryKey: jobsKey,
    enabled: sessionReady,
    queryFn: async ({ signal }) => {
      const startedAt = sequence.current
      return { jobs: await listJobs(signal), startedAt }
    },
    refetchInterval: connected ? 60000 : 3000,
  })

  useEffect(() => {
    if (!sessionReady) return

    let disposed = false
    let retry: ReturnType<typeof setTimeout> | undefined
    const connection = new HubConnectionBuilder().withUrl('/hubs/jobs')
      .withAutomaticReconnect([0, 1000, 3000, 5000])
      .configureLogging(LogLevel.None)
      .build()

    function resync() {
      if (disposed) return
      setConnected(true)
      void client.invalidateQueries({ queryKey: jobsKey })
    }

    async function connect() {
      try {
        await connection.start()
        if (disposed) await connection.stop()
        else resync()
      } catch {
        if (!disposed) retry = setTimeout(() => void connect(), 5000)
      }
    }

    connection.on('JobUpdated', (job: Job) => {
      if (!disposed) {
        const update = { job, sequence: ++sequence.current }
        setUpdates(current => saveUpdate(current, update))
      }
    })
    connection.onreconnecting(() => { if (!disposed) setConnected(false) })
    connection.onreconnected(resync)
    connection.onclose(() => {
      if (disposed) return
      setConnected(false)
      retry = setTimeout(() => void connect(), 5000)
    })
    void connect()

    return () => {
      disposed = true
      clearTimeout(retry)
      void connection.stop()
    }
  }, [client, sessionReady])

  useEffect(() => {
    const snapshot = list.data
    if (!snapshot) return
    const versions = new Map(snapshot.jobs.map(job => [job.id, job.revision]))
    setUpdates(current => {
      const retained = Object.entries(current).filter(([id, update]) => {
        const revision = versions.get(id)
        return revision === undefined
          ? update.sequence > snapshot.startedAt
          : update.job.revision > revision
      })
      return retained.length === Object.keys(current).length ? current : Object.fromEntries(retained)
    })
  }, [list.data])

  function accept(job: Job) {
    const update = { job, sequence: ++sequence.current }
    setUpdates(current => saveUpdate(current, update))
    void client.invalidateQueries({ queryKey: jobsKey })
  }

  const create = useMutation({ mutationFn: createJob, onSuccess: accept })
  const cancel = useMutation({ mutationFn: cancelJob, onSuccess: accept })

  const snapshot = list.data
  const jobs = new Map(snapshot?.jobs.map(job => [job.id, job]))
  for (const update of Object.values(updates)) {
    const { job } = update
    const previous = jobs.get(job.id)
    if (!previous && snapshot && update.sequence <= snapshot.startedAt) continue
    if ((previous?.revision ?? 0) < job.revision) jobs.set(job.id, job)
  }

  const now = Date.now()

  return {
    jobs: [...jobs.values()].filter(job => !expired(job, now)).sort((a, b) => Date.parse(b.createdAt) - Date.parse(a.createdAt)),
    connected,
    loading: list.isLoading,
    historyError: list.error,
    retryHistory: () => void list.refetch(),
    create,
    cancel,
  }
}

function saveUpdate(current: Record<string, LiveUpdate>, update: LiveUpdate) {
  const { id, revision } = update.job
  if ((current[id]?.job.revision ?? 0) >= revision) return current
  const now = Date.now()
  const retained = Object.entries(current).filter(([, entry]) => !expired(entry.job, now))
  return { ...Object.fromEntries(retained), [id]: update }
}

function expired(job: Job, now: number) {
  return job.finishedAt !== null && now - Date.parse(job.finishedAt) >= retention
}
