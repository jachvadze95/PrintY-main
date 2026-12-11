import type { PerspectiveCamera, Vector3 } from 'three'

/** One key press scales the camera's distance to the target by this much. */
export const ZOOM_STEP = 0.8

/** `+`/`=` zooms in, `-`/`_` zooms out; any other key is not a zoom key. */
export function zoomFactorForKey(key: string): number | undefined {
  if (key === '+' || key === '=') return ZOOM_STEP
  if (key === '-' || key === '_') return 1 / ZOOM_STEP
  return undefined
}

/** Moves the camera along its line to the target. */
export function zoomCamera(camera: PerspectiveCamera, target: Vector3, factor: number): void {
  camera.position.sub(target).multiplyScalar(factor).add(target)
}
