import { PerspectiveCamera, Vector3 } from 'three'
import { describe, expect, it } from 'vitest'
import { ZOOM_STEP, zoomCamera, zoomFactorForKey } from './keyboard-zoom'

describe('keyboard zoom', () => {
  it('zooms in on + and =, out on - and _, and ignores other keys', () => {
    expect(zoomFactorForKey('+')).toBe(ZOOM_STEP)
    expect(zoomFactorForKey('=')).toBe(ZOOM_STEP)
    expect(zoomFactorForKey('-')).toBeCloseTo(1 / ZOOM_STEP)
    expect(zoomFactorForKey('_')).toBeCloseTo(1 / ZOOM_STEP)
    expect(zoomFactorForKey('ArrowUp')).toBeUndefined()
  })

  it('moves the camera towards the target and back along the same line', () => {
    const camera = new PerspectiveCamera()
    const target = new Vector3(1, 1, 1)
    camera.position.set(11, 1, 1)

    zoomCamera(camera, target, ZOOM_STEP)
    expect(camera.position.x).toBeCloseTo(9)
    zoomCamera(camera, target, 1 / ZOOM_STEP)
    expect(camera.position.x).toBeCloseTo(11)
    expect(camera.position.y).toBeCloseTo(1)
  })
})
