import { describe, expect, it } from 'vitest'
import { Object3D, PerspectiveCamera, Vector3 } from 'three'
import { applyMeshProportions, clampProportion, previewFitDistance, previewFitRadius, previewViewDirection, previewViews, proportionPresets } from '../src/preview-view'
import { comparisonViewports, previewFitAspect, type ComparisonLayout } from '../src/viewport'

describe('preview view', () => {
  it('uses the WebUI width calibration without changing the original preset', () => {
    expect(proportionPresets).toEqual({ default: { width: 122, depth: 105 }, original: { width: 100, depth: 100 } })
  })

  it('scales width and depth independently around the model center', () => {
    const mesh = new Object3D(), center = new Vector3(3, -4, 6)
    applyMeshProportions(mesh, center, { width: 150, depth: 50 })
    expect(mesh.localToWorld(center.clone()).toArray()).toEqual(center.toArray())
    expect(mesh.localToWorld(center.clone().addScalar(2)).toArray()).toEqual([6, -2, 7])
    applyMeshProportions(mesh, center, proportionPresets.original)
    expect(mesh.position.length()).toBe(0)
    expect(mesh.scale.toArray()).toEqual([1, 1, 1])
    expect(previewFitRadius(2, { width: 150, depth: 50 })).toBe(3)
    expect(previewFitRadius(2, { width: 50, depth: 50 })).toBe(2)
  })

  it.each([[12, 50], [151, 150], [110.5, 111], [NaN, 112]])('clamps %s to %s', (value, expected) => {
    expect(clampProportion(value, 112)).toBe(expected)
  })

  it('uses the six model axes in paired order and keeps the poles draggable', () => {
    expect(previewViews).toEqual(['front', 'back', 'left', 'right', 'top', 'bottom'])
    const axes = [[0, 0, 1], [0, 0, -1], [-1, 0, 0], [1, 0, 0], [0, 1, 0], [0, -1, 0]]
    for (const [i, view] of previewViews.entries()) {
      const direction = previewViewDirection(view)
      expect(direction.distanceTo(new Vector3().fromArray(axes[i]!))).toBeLessThan(0.0011)
      expect(direction.x !== 0 || direction.z !== 0).toBe(true)
      expect(direction.length()).toBeCloseTo(1)
    }
  })

  it.each<[number, number, ComparisonLayout?]>([
    [1200, 510], [240, 590], [1201, 540, 'triple-x'], [901, 540, 'triple-x'], [940, 511, 'triple-y'],
  ])('does not stretch equal axes in a %d × %d viewport (%s)', (width, height, layout) => {
    const center = new Vector3(8, 3, 6)
    const camera = new PerspectiveCamera(50, 1, 0.01, 100)
    const aspect = previewFitAspect(width, height, layout)
    camera.position.copy(center).addScaledVector(previewViewDirection('front'), previewFitDistance(2, 50, aspect))
    camera.lookAt(center)
    camera.updateMatrixWorld()
    for (const viewport of layout ? comparisonViewports(width, height, layout) : [{ width, height }]) {
      camera.aspect = viewport.width / viewport.height
      camera.updateProjectionMatrix()
      expect(camera.aspect).toBeGreaterThanOrEqual(aspect)
      const x = center.clone().add(new Vector3(1, 0, 0)).project(camera).x * viewport.width
      const y = center.clone().add(new Vector3(0, 1, 0)).project(camera).y * viewport.height
      expect(x / y).toBeCloseTo(1, 10)
      expect(Math.abs(x)).toBeLessThan(viewport.width)
      expect(Math.abs(y)).toBeLessThan(viewport.height)
    }
  })
})
