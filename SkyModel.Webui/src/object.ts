export type ObjectMaterial = {
  source: 'Objects.level.bin'
  materialName: string
  shader: string
  diffuseTex: string
  normTex: string
  attribTex: string
  score: number
}

type BinaryString = { offset: number; text: string }

function baseMeshName(name: string) {
  return name.replace(/_(StripAnim|CompOcc|ZipPos|ZipUvs|StripNorm|StripUv13|NoOcc|NoCollision).*$/i, '').replace(/_\d+$/, '')
}

function findNeedle(bytes: Uint8Array, needle: Uint8Array, start: number) {
  for (let offset = start; offset <= bytes.length - needle.length; offset++) {
    if (bytes[offset] !== needle[0]) continue
    let matches = true
    for (let index = 1; index < needle.length; index++) {
      if (bytes[offset + index] !== needle[index]) { matches = false; break }
    }
    if (matches) return offset
  }
  return -1
}

function asciiStrings(bytes: Uint8Array, start: number, end: number) {
  const strings: BinaryString[] = []
  for (let cursor = start; cursor < end;) {
    while (cursor < end && (bytes[cursor] < 32 || bytes[cursor] > 126)) cursor++
    const offset = cursor
    while (cursor < end && bytes[cursor] >= 32 && bytes[cursor] <= 126) cursor++
    if (cursor - offset >= 3) strings.push({ offset, text: new TextDecoder().decode(bytes.subarray(offset, cursor)) })
  }
  return strings
}

function first(parameters: Map<string, string>, names: string[]) {
  for (const name of names) { const value = parameters.get(name); if (value) return value }
  return ''
}

function score(material: Omit<ObjectMaterial, 'score'>, meshName: string) {
  const base = baseMeshName(meshName).toLowerCase()
  let value = 0
  if (material.diffuseTex) {
    value += 4
    const diffuse = material.diffuseTex.toLowerCase()
    if (diffuse === base) value += 4
    else if (diffuse.startsWith(base) || base.startsWith(diffuse)) value += 2
  }
  if (material.normTex) {
    value += 2
    if (!['upnormal', 'flatnormal', 'defaultnormal'].includes(material.normTex.toLowerCase())) value += 2
  }
  if (material.attribTex) value += 2
  if (material.shader) value += 3
  return value
}

function extractAt(bytes: Uint8Array, hit: number, meshName: string, shaderNames: Set<string>) {
  const prior = asciiStrings(bytes, Math.max(0, hit - 0x300), Math.min(bytes.length, hit + 0x80)).filter((item) => item.offset < hit)
  if (!prior.length) return undefined
  const parameters = new Map<string, string>(), valueOffsets = new Set<number>()
  for (let index = 0; index + 1 < prior.length; index++) {
    const current = prior[index], next = prior[index + 1]
    if (!current.text.startsWith('u_') || next.text.startsWith('u_') || next.text.startsWith('BstNode_')) continue
    parameters.set(current.text, next.text); valueOffsets.add(next.offset)
  }
  const diffuseTex = first(parameters, ['u_diffuse1Tex', 'u_diffuseTex', 'u_tex', 'u_mainTex'])
  const normTex = first(parameters, ['u_normTex', 'u_normalTex'])
  const attribTex = first(parameters, ['u_attribTex'])
  let shader = ''
  for (let index = prior.length - 1; index >= 0; index--) {
    const candidate = prior[index]
    if (!valueOffsets.has(candidate.offset) && !candidate.text.startsWith('u_') && !candidate.text.startsWith('BstNode_') && shaderNames.has(candidate.text)) { shader = candidate.text; break }
  }
  if (!diffuseTex && !normTex && !attribTex && !shader) return undefined
  const material = { source: 'Objects.level.bin' as const, materialName: meshName, shader, diffuseTex, normTex, attribTex }
  return { ...material, score: score(material, meshName) }
}

export function findObjectMaterial(buffer: ArrayBuffer, meshName: string, knownShaders: string[]) {
  const bytes = new Uint8Array(buffer), shaderNames = new Set(knownShaders)
  const candidates = [...new Set([meshName, baseMeshName(meshName)].filter(Boolean))]
  let best: ObjectMaterial | undefined
  for (const candidate of candidates) {
    const needle = new TextEncoder().encode(candidate)
    for (let cursor = 0; cursor <= bytes.length - needle.length;) {
      const hit = findNeedle(bytes, needle, cursor)
      if (hit < 0) break
      const material = extractAt(bytes, hit, meshName, shaderNames)
      if (material && (!best || material.score > best.score)) best = material
      cursor = hit + 1
    }
  }
  return best
}
