/** NetEase pak entries are rooted at Data/; the viewer expects an initial/ package. */
export function normalizeNeteasePath(value: string): string {
  const path = value.replaceAll('\\', '/').replace(/^\/+/, '')
  if (path.startsWith('initial/')) return path
  return `initial/${path.replace(/^Data\//i, 'Data/')}`
}
