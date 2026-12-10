import { Vector3, type Box3 } from 'three'

export interface CameraFrame {
  /** Where the camera looks: the middle of the model. */
  target: [number, number, number]
  /** Camera position, at a three-quarter view from above. */
  position: [number, number, number]
  near: number
  far: number
}

/** Places a perspective camera so the whole bounding box fits the view. */
export function frameBox(box: Box3, fovDegrees: number, aspect: number): CameraFrame {
  const centre = box.getCenter(new Vector3())
  const radius = Math.max(box.getSize(new Vector3()).length() / 2, 1e-3)
  const halfVertical = (fovDegrees * Math.PI) / 360
  const halfHorizontal = Math.atan(Math.tan(halfVertical) * Math.max(aspect, 1e-3))
  const distance = (radius / Math.sin(Math.min(halfVertical, halfHorizontal))) * 1.1
  const offset = new Vector3(1, 0.8, 1).normalize().multiplyScalar(distance)
  return {
    target: [centre.x, centre.y, centre.z],
    position: [centre.x + offset.x, centre.y + offset.y, centre.z + offset.z],
    near: distance / 100,
    far: distance * 100,
  }
}
