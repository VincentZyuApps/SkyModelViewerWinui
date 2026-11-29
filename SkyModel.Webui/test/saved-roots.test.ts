import { describe, expect, it } from 'vitest'
import { LAST_CLIENT_KEY, ROOT_KEYS, isClientKind, pickAutoLoad } from '../src/client/saved-roots'

const handle = {} as FileSystemDirectoryHandle

describe('saved client roots', () => {
  it('uses separate IndexedDB keys for each client', () => {
    expect(ROOT_KEYS.steam).toBe('sky-root:steam')
    expect(ROOT_KEYS.netease).toBe('sky-root:netease')
    expect(LAST_CLIENT_KEY).toBe('sky-last-client')
    expect(isClientKind('steam')).toBe(true)
    expect(isClientKind('netease')).toBe(true)
    expect(isClientKind('sky-root')).toBe(false)
  })

  it('prefers the last used client', () => {
    expect(pickAutoLoad({ steam: handle, netease: handle }, 'netease', true)).toBe('netease')
  })

  it('auto-loads a single saved client', () => {
    expect(pickAutoLoad({ netease: handle }, undefined, true)).toBe('netease')
    expect(pickAutoLoad({ steam: handle }, undefined, true)).toBe('steam')
  })

  it('does not guess when both exist without a last client', () => {
    expect(pickAutoLoad({ steam: handle, netease: handle }, undefined, true)).toBeUndefined()
  })

  it('honors the disabled switch', () => {
    expect(pickAutoLoad({ steam: handle }, 'steam', false)).toBeUndefined()
  })
})
