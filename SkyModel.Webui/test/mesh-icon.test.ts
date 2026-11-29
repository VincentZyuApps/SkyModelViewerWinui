import { describe, expect, it } from 'vitest'
import type { MeshEntry } from '../src/material'
import { findMeshEntry, normalizeMeshName } from '../src/icons/mesh'

describe('mesh icon matching', () => {
  it('matches outfit names and mesh variants', () => {
    const entries = [
      { path: 'initial/Data/Meshes/Bin/CharSkyKid_Body_Ghost_StripAnim_CompOcc_ZipPos.mesh', handle: {} as never },
      { path: 'initial/Data/Meshes/Bin/AF_S27_CivilianTent_03.mesh', handle: {} as never },
    ] as MeshEntry[]
    const outfit = {
      name: 'CharSkyKid_Body_Ghost',
      icon: 'UiOutfitBodyClassicDress',
      type: 'body',
      season: '',
      mesh: 'Body_Ghost',
    }
    expect(findMeshEntry(entries, outfit)?.path).toContain('CharSkyKid_Body_Ghost')
    expect(normalizeMeshName('CharSkyKid_Body_Ghost_StripAnim_CompOcc_ZipPos.mesh')).toBe('charskykid_body_ghost')
    expect(normalizeMeshName('Body_AP10Overalls_01.mesh')).toBe('body_ap10overalls')
  })
})