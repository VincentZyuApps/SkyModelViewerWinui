import { describe, expect, it } from 'vitest'
import { findObjectMaterial } from '../src/object'

function objectBuffer(strings: string[]) { return new TextEncoder().encode(strings.join('\0')).buffer }

describe('findObjectMaterial', () => {
  it('extracts the diffuse texture and shader before a mesh reference', () => {
    const buffer = objectBuffer(['Mesh', 'u_normTex', 'White', 'u_diffuse1Tex', 'Green', 'CharKidMask02C'])
    expect(findObjectMaterial(buffer, 'CharKidMask02C', ['Mesh'])).toMatchObject({ shader: 'Mesh', diffuseTex: 'Green', normTex: 'White', score: 11 })
  })

  it('selects the highest scoring material across repeated references', () => {
    const buffer = objectBuffer(['Mesh', 'u_diffuse1Tex', 'White', 'SampleMesh', 'padding', 'Avatar', 'u_attribTex', 'Mask', 'u_normTex', 'DetailNormal', 'u_diffuse1Tex', 'SampleMesh', 'SampleMesh'])
    expect(findObjectMaterial(buffer, 'SampleMesh', ['Mesh', 'Avatar'])).toMatchObject({ shader: 'Avatar', diffuseTex: 'SampleMesh', normTex: 'DetailNormal', attribTex: 'Mask', score: 17 })
  })

  it('returns undefined when the mesh has no nearby material parameters', () => {
    expect(findObjectMaterial(objectBuffer(['unrelated', 'SampleMesh']), 'SampleMesh', ['Mesh'])).toBeUndefined()
  })
})
