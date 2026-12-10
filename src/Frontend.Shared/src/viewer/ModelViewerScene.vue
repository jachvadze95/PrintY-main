<script setup lang="ts">
import { useTres } from '@tresjs/core'
import {
  AmbientLight,
  DirectionalLight,
  Mesh,
  MeshStandardMaterial,
  PerspectiveCamera,
  type BufferGeometry,
  type Box3,
} from 'three'
import { OrbitControls } from 'three/addons/controls/OrbitControls.js'
import { onBeforeUnmount, watch } from 'vue'
import { frameBox } from './frame'

// Lives inside TresCanvas. The scene is built with three directly (no Tres template tags), so
// the host app needs no Vue compiler options for TresJS.
const { geometry } = defineProps<{ geometry: BufferGeometry }>()

const { scene, camera, renderer, invalidate } = useTres()

const material = new MeshStandardMaterial({ color: 0xb4bcc8, roughness: 0.6, metalness: 0.1 })
const ambient = new AmbientLight(0xffffff, 1.2)
const key = new DirectionalLight(0xffffff, 2.5)
let mesh: Mesh | undefined
let controls: OrbitControls | undefined

function frame(source: BufferGeometry) {
  const active = camera.value
  const canvas = renderer.domElement
  if (!(active instanceof PerspectiveCamera) || !source.boundingBox) return
  const aspect = canvas.clientWidth > 0 && canvas.clientHeight > 0 ? active.aspect : 1
  const box: Box3 = source.boundingBox
  const view = frameBox(box, active.fov, aspect)
  active.near = view.near
  active.far = view.far
  active.position.set(...view.position)
  active.updateProjectionMatrix()
  if (!controls) {
    controls = new OrbitControls(active, canvas)
    controls.enableDamping = false
    controls.addEventListener('change', invalidate)
    // Arrow keys pan; the canvas must be focusable for them to arrive.
    canvas.tabIndex = 0
    controls.listenToKeyEvents(canvas)
  }
  controls.target.set(...view.target)
  controls.update()
  key.position.set(...view.position)
}

// The canvas creates its default camera after the first render; wait for it.
watch(
  [() => geometry, camera],
  ([next, active]) => {
    if (!active) return
    if (mesh) scene.value.remove(mesh)
    mesh = new Mesh(next, material)
    scene.value.add(mesh)
    if (!scene.value.children.includes(ambient)) scene.value.add(ambient, key)
    frame(next)
    invalidate()
  },
  { immediate: true },
)

onBeforeUnmount(() => {
  controls?.dispose()
  if (mesh) scene.value.remove(mesh)
  scene.value.remove(ambient, key)
  material.dispose()
})
</script>

<template>
  <slot />
</template>
