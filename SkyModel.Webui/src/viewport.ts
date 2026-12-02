export type ComparisonLayout = 'triple-x' | 'triple-y'

export interface Viewport {
  x: number
  y: number
  width: number
  height: number
}

function thirds(length: number): readonly [number, number, number, number] {
  return [0, Math.floor(length / 3), Math.floor(length * 2 / 3), length]
}

export function comparisonViewports(width: number, height: number, layout: ComparisonLayout): Viewport[] {
  if (layout === 'triple-x') {
    const edges = thirds(width)
    return [0, 1, 2].map((index) => ({
      x: edges[index]!,
      y: 0,
      width: edges[index + 1]! - edges[index]!,
      height,
    }))
  }

  const edges = thirds(height)
  return [2, 1, 0].map((index) => ({
    x: 0,
    y: edges[index]!,
    width,
    height: edges[index + 1]! - edges[index]!,
  }))
}

export function previewFitAspect(width: number, height: number, layout?: ComparisonLayout) {
  // Fit for the narrowest cell so all comparison panels can use the same camera.
  if (layout === 'triple-x') width = Math.floor(width / 3)
  if (layout === 'triple-y') height = Math.ceil(height / 3)
  return Math.max(width, 1) / Math.max(height, 1)
}
