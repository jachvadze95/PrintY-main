import { createServer, get, type Server } from 'node:http'
import type { AddressInfo } from 'node:net'
import { toNodeListener } from 'h3'
import { afterEach, describe, expect, it } from 'vitest'
import type { ApiProxyOptions } from '../utils/api-proxy'
import { bffHarness } from './bff-harness'

// The proxy behind a real Node listener on loopback, as Nitro's node server runs it. The web
// harness cannot show what happens to the browser's connection when a streamed body fails.

const servers: Server[] = []

afterEach(async () => {
  await Promise.all(servers.splice(0).map((server) => new Promise((done) => server.close(done))))
})

async function serve(
  upstream: (request: Request) => Response | Promise<Response>,
  options?: ApiProxyOptions,
) {
  const harness = bffHarness(upstream, options)
  const server = createServer(toNodeListener(harness.app))
  servers.push(server)
  await new Promise<void>((ready) => server.listen(0, '127.0.0.1', ready))
  return { ...harness, port: (server.address() as AddressInfo).port }
}

interface ClientResult {
  status: number | undefined
  body: string
  /** True only when the whole response arrived and ended normally. */
  complete: boolean
}

/** GETs `path` and resolves when the response ends or breaks; fails after `withinMs`. */
function fetchFromProxy(port: number, path: string, withinMs = 2000): Promise<ClientResult> {
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error('The client connection hung.')), withinMs)
    const finish = (result: ClientResult) => {
      clearTimeout(timer)
      resolve(result)
    }
    const request = get({ host: '127.0.0.1', port, path, headers: { 'x-printx-request': '1' } })
    request.on('error', () => finish({ status: undefined, body: '', complete: false }))
    request.on('response', (response) => {
      let body = ''
      response.setEncoding('latin1')
      response.on('data', (chunk: string) => (body += chunk))
      response.on('error', () => {})
      response.on('close', () =>
        finish({ status: response.statusCode, body, complete: response.complete }),
      )
    })
  })
}

const chunk = new Uint8Array(1024).fill(120)

describe('/api/** proxy on a Node listener', () => {
  it('sends a complete response and the socket address as X-Forwarded-For', async () => {
    const { port, calls } = await serve(() => Response.json({ ok: true }))

    const result = await fetchFromProxy(port, '/api/models')

    expect(result).toEqual({ status: 200, body: '{"ok":true}', complete: true })
    expect(calls[0]!.headers.get('x-forwarded-for')).toMatch(/^(::ffff:)?127\.0\.0\.1$/)
  })

  it('breaks the connection when a streamed response passes the size limit', async () => {
    const { port, logs } = await serve(
      () =>
        new Response(
          new ReadableStream({
            pull(controller) {
              controller.enqueue(chunk)
            },
          }),
        ),
      { maxResponseBytes: 4 * 1024 },
    )

    const result = await fetchFromProxy(port, '/api/models')

    // Broken, not truncated-but-complete; it may break before the headers flush.
    expect(result.complete).toBe(false)
    expect(result.body.length).toBeLessThanOrEqual(4 * 1024)
    expect(logs).toContain('API proxy: response stopped (size limit, upstream error or timeout).')
  })

  it('breaks the connection when the upstream body fails mid-stream', async () => {
    const { port } = await serve(
      () =>
        new Response(
          new ReadableStream({
            start(controller) {
              controller.enqueue(chunk)
              setTimeout(() => controller.error(new Error('upstream reset')), 20)
            },
          }),
        ),
    )

    const result = await fetchFromProxy(port, '/api/models')

    expect(result.complete).toBe(false)
  })

  it('breaks the connection and aborts the call when the body stalls past the time limit', async () => {
    const { port, calls } = await serve(
      (upstream) =>
        new Response(
          new ReadableStream({
            start(controller) {
              controller.enqueue(chunk)
              // A real fetch errors the body when its signal aborts.
              upstream.signal.addEventListener('abort', () =>
                controller.error(upstream.signal.reason),
              )
            },
          }),
        ),
      { timeoutMs: 100 },
    )

    const result = await fetchFromProxy(port, '/api/models')

    expect(result.complete).toBe(false)
    expect(calls[0]!.signal.aborted).toBe(true)
  })

  it('aborts the upstream call when the browser disconnects', async () => {
    let aborted!: () => void
    const upstreamAborted = new Promise<void>((resolve) => (aborted = resolve))
    const { port } = await serve(
      (upstream) =>
        new Response(
          new ReadableStream({
            start(controller) {
              upstream.signal.addEventListener('abort', () => {
                aborted()
                controller.error(upstream.signal.reason)
              })
            },
            async pull(controller) {
              await new Promise((wait) => setTimeout(wait, 5))
              if (!upstream.signal.aborted) {
                controller.enqueue(chunk)
              }
            },
          }),
        ),
    )

    const request = get({
      host: '127.0.0.1',
      port,
      path: '/api/models',
      headers: { 'x-printx-request': '1' },
    })
    request.on('error', () => {})
    request.on('response', (response) => response.once('data', () => request.destroy()))

    await expect(
      Promise.race([
        upstreamAborted.then(() => 'aborted'),
        new Promise((resolve) => setTimeout(() => resolve('still running'), 2000)),
      ]),
    ).resolves.toBe('aborted')
  })
})
