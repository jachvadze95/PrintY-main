import type { BufferGeometry } from 'three'
import { STLLoader } from 'three/addons/loaders/STLLoader.js'

/** The bytes are not a readable STL, or the file could not be fetched. */
export class StlError extends Error {
  override readonly name = 'StlError'
}

/** An STL as bytes, or a URL (a `blob:` URL of a picked file, or a same-origin path). */
export type StlSource = ArrayBuffer | string

/** Parses binary or ASCII STL. Throws StlError for empty or malformed input. */
export function parseStl(buffer: ArrayBuffer): BufferGeometry {
  if (buffer.byteLength === 0) throw new StlError('The file is empty.')
  let geometry: BufferGeometry
  try {
    geometry = new STLLoader().parse(buffer)
  } catch (cause) {
    throw new StlError('The file is not a valid STL.', { cause })
  }
  const position = geometry.getAttribute('position')
  // The loader is lenient: garbage bytes can yield zero or non-finite triangles.
  if (!position || position.count < 3 || !hasFiniteValues(position.array)) {
    geometry.dispose()
    throw new StlError('The file has no readable triangles.')
  }
  geometry.computeBoundingBox()
  return geometry
}

function hasFiniteValues(values: ArrayLike<number>): boolean {
  for (let i = 0; i < values.length; i++) {
    if (!Number.isFinite(values[i])) return false
  }
  return true
}

/** Loads an STL from bytes or a URL into a geometry. Throws StlError on any failure. */
export async function loadStl(source: StlSource): Promise<BufferGeometry> {
  if (typeof source !== 'string') return parseStl(source)
  let response: Response
  try {
    response = await fetch(source)
  } catch (cause) {
    throw new StlError('The file could not be fetched.', { cause })
  }
  if (!response.ok) throw new StlError(`The file could not be fetched (${response.status}).`)
  return parseStl(await response.arrayBuffer())
}
