import { afterEach, describe, expect, it, vi } from 'vitest'
import { Box3, Vector3 } from 'three'
import { frameBox } from './frame'
import { binaryTriangle } from './fixtures'
import { loadStl, parseStl, StlError } from './stl'

const asciiTriangle = `solid t
facet normal 0 0 1
 outer loop
  vertex 0 0 0
  vertex 10 0 0
  vertex 0 10 0
 endloop
endfacet
endsolid t`

afterEach(() => vi.unstubAllGlobals())

describe('parseStl', () => {
  it('reads a binary STL and its bounding box', () => {
    const geometry = parseStl(binaryTriangle())

    expect(geometry.getAttribute('position').count).toBe(3)
    expect(geometry.boundingBox?.max.toArray()).toEqual([10, 10, 0])
  })

  it('reads an ASCII STL', () => {
    const geometry = parseStl(new TextEncoder().encode(asciiTriangle).buffer as ArrayBuffer)

    expect(geometry.getAttribute('position').count).toBe(3)
  })

  it('rejects an empty file', () => {
    expect(() => parseStl(new ArrayBuffer(0))).toThrow(StlError)
  })

  it('rejects bytes that are not an STL', () => {
    const text = new TextEncoder().encode('this is not a model at all').buffer as ArrayBuffer

    expect(() => parseStl(text)).toThrow(StlError)
  })

  it('rejects a binary STL with non-finite coordinates', () => {
    const buffer = binaryTriangle()
    new DataView(buffer).setFloat32(96, Number.NaN, true)

    expect(() => parseStl(buffer)).toThrow(StlError)
  })
})

describe('loadStl', () => {
  it('parses bytes directly', async () => {
    const geometry = await loadStl(binaryTriangle())

    expect(geometry.getAttribute('position').count).toBe(3)
  })

  it('fetches a URL', async () => {
    const fetchMock = vi.fn(async () => new Response(binaryTriangle()))
    vi.stubGlobal('fetch', fetchMock)

    const geometry = await loadStl('blob:model')

    expect(fetchMock).toHaveBeenCalledWith('blob:model')
    expect(geometry.getAttribute('position').count).toBe(3)
  })

  it('throws StlError when the URL answers an error status', async () => {
    vi.stubGlobal('fetch', async () => new Response('nope', { status: 404 }))

    await expect(loadStl('/missing.stl')).rejects.toBeInstanceOf(StlError)
  })

  it('throws StlError when the request fails', async () => {
    vi.stubGlobal('fetch', async () => {
      throw new TypeError('network')
    })

    await expect(loadStl('/down.stl')).rejects.toBeInstanceOf(StlError)
  })
})

describe('frameBox', () => {
  const box = new Box3(new Vector3(0, 0, 0), new Vector3(10, 10, 10))

  it('looks at the middle of the model', () => {
    expect(frameBox(box, 50, 1).target).toEqual([5, 5, 5])
  })

  it('moves further away for a narrower view', () => {
    const wide = frameBox(box, 50, 2)
    const narrow = frameBox(box, 50, 0.5)
    const distance = (frame: ReturnType<typeof frameBox>) =>
      new Vector3(...frame.position).distanceTo(new Vector3(...frame.target))

    expect(distance(narrow)).toBeGreaterThan(distance(wide))
  })

  it('keeps the whole model between the near and far planes', () => {
    const frame = frameBox(box, 50, 1)
    const distance = new Vector3(...frame.position).distanceTo(new Vector3(...frame.target))

    expect(frame.near).toBeLessThan(distance)
    expect(frame.far).toBeGreaterThan(distance)
  })
})
