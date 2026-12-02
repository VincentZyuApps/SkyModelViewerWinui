import { Vector3, type Object3D } from 'three'
import catalog from './preview-view.json'

export type PreviewProportions = { width: number; depth: number }
export type PreviewView = keyof typeof catalog.views
export const proportionPresets = {
  ...catalog.presets,
  // Calibrate the width for WebUI's default camera without changing WinUI's preset.
  default: { ...catalog.presets.default, width: 122 },
}
export const previewViews = Object.keys(catalog.views) as PreviewView[]
export const proportionLimits = { min: catalog.minPercent, max: catalog.maxPercent }

export function clampProportion(value: number, fallback: number) {
  return Number.isFinite(value) ? Math.round(Math.min(proportionLimits.max, Math.max(proportionLimits.min, value))) : fallback
}

export function applyMeshProportions(mesh: Object3D, center: Vector3, proportions: PreviewProportions) {
  const x = proportions.width / 100, z = proportions.depth / 100
  mesh.scale.set(x, 1, z)
  mesh.position.set(center.x * (1 - x), 0, center.z * (1 - z))
}

export function previewViewDirection(view: PreviewView) {
  const [x, y, z] = catalog.views[view] as [number, number, number]
  // Stay just off the poles so the orbit camera retains a stable screen-up direction.
  return y ? new Vector3(0, y * Math.cos(catalog.poleOffsetRadians), y * Math.sin(catalog.poleOffsetRadians)) : new Vector3(x, y, z)
}

export function previewFitRadius(radius: number, proportions: PreviewProportions) {
  return Math.max(0.0001, radius) * Math.max(1, proportions.width / 100, proportions.depth / 100)
}

export function previewFitDistance(radius: number, verticalFovDegrees: number, aspect: number) {
  const verticalTangent = Math.tan(verticalFovDegrees * Math.PI / 360)
  const halfAngle = Math.atan(verticalTangent * Math.min(1, Math.max(aspect, 0.0001)))
  return radius * catalog.fitPadding / Math.sin(halfAngle)
}
