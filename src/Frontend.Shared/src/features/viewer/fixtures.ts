/** One-triangle binary STL. */
export function binaryTriangle(): ArrayBuffer {
  const buffer = new ArrayBuffer(84 + 50)
  const view = new DataView(buffer)
  view.setUint32(80, 1, true)
  const vertices = [0, 0, 0, 10, 0, 0, 0, 10, 0]
  vertices.forEach((value, i) => view.setFloat32(96 + i * 4, value, true))
  return buffer
}
