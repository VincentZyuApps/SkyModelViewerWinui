import './style.css'
import '@free-fonts/lxgw-wenkai/lxgw-wenkai.css'
import * as THREE from 'three'
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js'
import { Check, ChevronRight, Copy, CornerDownLeft, Eraser, X, createElement as createIcon } from 'lucide'
import { initializeLogger, log } from './logger'
import { buildModelInfo, type FileInfo, type GeometryInfo, type MaterialInfo, type RendererInfo } from './info'
import { shortcutAction, stepIndex, stepMode, type ViewMode } from './keys'
import { parseMesh, meshDiagnostics, type MeshData } from './mesh'
import { MaterialResolver, type MeshEntry, type ObjectEntry, type ResolvedTexture } from './material'
import { OperationGate, type OperationKind, type OperationToken } from './operation'
import { textureFromFile } from './texture'
import { comparisonViewports } from './viewport'
import { createNeteaseAssets, detectClient } from './client/netease'
import { asDirectory, type ClientKind, type DirectoryHandleLike } from './client/types'
import { LAST_CLIENT_KEY, ROOT_KEYS, isClientKind, pickAutoLoad, type SavedRoots } from './client/saved-roots'
import { initIconPanel } from './icons/panel'
import { findMeshEntry, getMeshIconIndex, renderMeshIcon, resetMeshIconCache, type MeshIconIndex } from './icons/mesh'
import type { OutfitEntry } from './icons/atlas'

void initializeLogger()

const app = document.querySelector<HTMLDivElement>('#app')!
app.innerHTML = `
  <header>
    <div class="header-brand"><img class="brand-logo" src="${import.meta.env.BASE_URL}brand/sky-model-viewer-64.png" width="52" height="52" alt=""><div><h1>Sky Model Viewer</h1><div class="brand-status"><p id="install">未选择 Sky 安装目录</p><span id="client-badge" class="client-badge" data-kind="none" aria-live="polite">未选择</span><button id="client-info" class="client-info" type="button">ℹ️ 点击查看当前 Sky 客户端信息</button></div></div></div>
    <div class="header-actions">
      <button id="icons" class="theme">🖼️ 本地图标索引</button>
      <button id="font" class="theme">🔤 设计字体</button>
      <button id="theme" class="theme">🖥️ 跟随系统</button>
      <button id="index" class="theme" disabled>🔍 索引资源</button>
      <button id="choose" class="primary">📁 选择 Sky 安装目录</button>
    </div>
  </header>
  <div id="notification-region" aria-live="polite" aria-atomic="true"><div id="notification" hidden></div></div>
  <main>
    <aside>
      <strong id="count">未加载索引</strong><span id="progress"></span>
      <div class="restore-row" aria-label="恢复已记住的客户端">
        <button id="restore-steam" class="theme restore-btn" type="button" disabled>↩️ 恢复TGC国际服 🌍</button>
        <button id="restore-netease" class="theme restore-btn" type="button" disabled>↩️ 恢复网易国服 🏮</button>
      </div>
      <div class="page-size-row">
        <label for="page-size">每页显示</label>
        <select id="page-size">
          <option value="10">10</option>
          <option value="20">20</option>
          <option value="50">50</option>
          <option value="100" selected>100</option>
          <option value="200">200</option>
        </select>
      </div>
      <label class="toggle auto-load"><input id="auto-load" type="checkbox"><span></span>🔁 自动加载上次使用的客户端</label>
      <label class="toggle auto-render"><input id="auto-render" type="checkbox"><span></span>⚡ 切换模型时立即渲染</label>
      <label class="toggle only-icons"><input id="only-icons" type="checkbox" disabled><span></span>🖼️ 只显示有图标</label>
      <input id="filter" type="search" placeholder="筛选模型名称或路径" disabled>
      <div id="pagination-top" class="mesh-pagination" aria-label="分页（顶部）"></div>
      <div id="list" aria-keyshortcuts="ArrowUp ArrowDown W S"></div>
      <div id="pagination-bottom" class="mesh-pagination" aria-label="分页（底部）"></div>
    </aside>
    <section>
      <div class="toolbar">
        <div class="selection-heading">
          <div id="selection-info"><strong id="title">未选择模型</strong><span id="meta" aria-live="polite"></span></div>
          <div id="selection-loading" hidden><span class="spinner" aria-hidden="true"></span><div><strong>正在切换模型</strong><span id="selection-loading-stage">正在读取模型...</span></div></div>
        </div>
        <div class="viewer-actions">
          <label class="toggle"><input id="show-arrows" type="checkbox"><span></span>方向箭头</label>
          <label class="toggle"><input id="invert-h" type="checkbox"><span></span>水平旋转反转</label>
          <label class="toggle"><input id="invert-v" type="checkbox"><span></span>垂直旋转反转</label>
          <button id="render" class="primary" aria-keyshortcuts="Enter" disabled></button>
          <button id="clear" class="theme clear-preview" title="取消模型选择并清空预览" disabled></button>
          <div class="modes" aria-keyshortcuts="A D">
            <button data-mode="white">白模</button><button data-mode="color">贴图</button><button data-mode="wire">线框</button>
            <button data-mode="triple-x" class="active">三栏左右</button><button data-mode="triple-y">三栏上下</button>
          </div>
          <span id="mode-busy" class="spinner mode-spinner" aria-hidden="true"></span>
        </div>
      </div>
      <div id="stage" data-layout="triple-x"><div id="compare-labels"><span>白模</span><span>贴图</span><span>线框</span></div><div id="stage-loading" hidden><span class="spinner" aria-hidden="true"></span><strong>正在切换模型</strong><span id="stage-loading-stage">正在读取模型...</span></div><div id="stage-hint">左键拖动平移 · 中键拖动旋转 · 滚轮缩放</div></div>
      <p id="empty">选择左侧模型后点击渲染</p>
      <details id="model-info" hidden>
        <summary class="model-info-header">
          <div id="detail-info-header"><span id="info-chevron" aria-hidden="true"></span><span id="model-icon" class="model-icon" title="模型图标" aria-hidden="true">❓</span><strong>模型信息</strong><span id="detail-summary">已选择，等待渲染</span></div>
          <div id="detail-loading-header" hidden><span class="spinner" aria-hidden="true"></span><strong>正在切换模型</strong><span id="detail-loading-stage">正在读取模型...</span></div>
          <button id="copy-info" class="theme" title="将完整模型信息复制为 JSON" disabled></button>
        </summary>
        <dl id="details" aria-label="所选模型信息"></dl>
        <div id="details-loading" hidden><span class="spinner" aria-hidden="true"></span><span>模型信息将在加载完成后显示</span></div>
      </details>
    </section>
  </main>
  <div id="icon-panel" class="icon-panel" hidden>
    <div class="icon-backdrop" data-icon-close></div>
    <div class="icon-dialog" role="dialog" aria-modal="true" aria-labelledby="icon-title">
      <div class="icon-head">
        <strong id="icon-title">本地图标</strong>
        <input id="icon-filter" type="search" placeholder="筛选名称 / 类型 / 季节" aria-label="筛选本地图标">
        <button id="icon-close" class="theme" type="button">关闭</button>
      </div>
      <p id="icon-status" class="icon-status" aria-live="polite"></p>
      <p id="icon-feedback" class="icon-feedback" hidden aria-live="polite"></p>
      <div id="icon-grid" class="icon-grid"></div>
    </div>
  </div>`

const choose = document.querySelector<HTMLButtonElement>('#choose')!
const restoreSteam = document.querySelector<HTMLButtonElement>('#restore-steam')!
const restoreNetease = document.querySelector<HTMLButtonElement>('#restore-netease')!
const clientBadge = document.querySelector<HTMLElement>('#client-badge')!
const themeButton = document.querySelector<HTMLButtonElement>('#theme')!
const fontButton = document.querySelector<HTMLButtonElement>('#font')!
const indexButton = document.querySelector<HTMLButtonElement>('#index')!
const renderButton = document.querySelector<HTMLButtonElement>('#render')!
const clearButton = document.querySelector<HTMLButtonElement>('#clear')!
const autoLoad = document.querySelector<HTMLInputElement>('#auto-load')!
const autoRender = document.querySelector<HTMLInputElement>('#auto-render')!
const onlyIcons = document.querySelector<HTMLInputElement>('#only-icons')!
const pageSizeSelect = document.querySelector<HTMLSelectElement>('#page-size')!
const paginationTop = document.querySelector<HTMLElement>('#pagination-top')!
const paginationBottom = document.querySelector<HTMLElement>('#pagination-bottom')!
const showArrows = document.querySelector<HTMLInputElement>('#show-arrows')!
const invertHorizontal = document.querySelector<HTMLInputElement>('#invert-h')!
const invertVertical = document.querySelector<HTMLInputElement>('#invert-v')!
const filter = document.querySelector<HTMLInputElement>('#filter')!
const list = document.querySelector<HTMLDivElement>('#list')!
const count = document.querySelector<HTMLElement>('#count')!
const progress = document.querySelector<HTMLElement>('#progress')!
const install = document.querySelector<HTMLElement>('#install')!
const clientInfoButton = document.querySelector<HTMLButtonElement>('#client-info')!
clientInfoButton.addEventListener('click', (event) => {
  event.stopPropagation()
  showClientInfoPopover(clientInfoButton)
})
const title = document.querySelector<HTMLElement>('#title')!
const meta = document.querySelector<HTMLElement>('#meta')!
const selectionInfo = document.querySelector<HTMLElement>('#selection-info')!
const selectionLoading = document.querySelector<HTMLElement>('#selection-loading')!
const selectionLoadingStage = document.querySelector<HTMLElement>('#selection-loading-stage')!
const modelInfo = document.querySelector<HTMLDetailsElement>('#model-info')!
const detailSummary = document.querySelector<HTMLElement>('#detail-summary')!
const details = document.querySelector<HTMLDListElement>('#details')!
const detailInfoHeader = document.querySelector<HTMLElement>('#detail-info-header')!
const detailLoadingHeader = document.querySelector<HTMLElement>('#detail-loading-header')!
const detailLoadingStage = document.querySelector<HTMLElement>('#detail-loading-stage')!
const detailsLoading = document.querySelector<HTMLElement>('#details-loading')!
const infoChevron = document.querySelector<HTMLElement>('#info-chevron')!
const copyInfoButton = document.querySelector<HTMLButtonElement>('#copy-info')!
const empty = document.querySelector<HTMLElement>('#empty')!
const stage = document.querySelector<HTMLDivElement>('#stage')!
const stageLoading = document.querySelector<HTMLElement>('#stage-loading')!
const stageLoadingStage = document.querySelector<HTMLElement>('#stage-loading-stage')!
const notification = document.querySelector<HTMLElement>('#notification')!
const modeBusy = document.querySelector<HTMLElement>('#mode-busy')!
const modeButtons = [...document.querySelectorAll<HTMLButtonElement>('[data-mode]')]
const modelIcon = document.querySelector<HTMLElement>('#model-icon')!

const scene = new THREE.Scene(); scene.background = new THREE.Color(0xf7f8fa)
const camera = new THREE.PerspectiveCamera(50, 1, 0.01, 1_000_000)
const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' }); renderer.setPixelRatio(Math.min(devicePixelRatio, 2)); renderer.outputColorSpace = THREE.SRGBColorSpace; stage.append(renderer.domElement)
const renderSize = new THREE.Vector2()
const controls = new OrbitControls(camera, renderer.domElement); controls.enableDamping = true
controls.mouseButtons.LEFT = THREE.MOUSE.PAN
controls.mouseButtons.MIDDLE = THREE.MOUSE.ROTATE
controls.mouseButtons.RIGHT = -1 as THREE.MOUSE
const orbitRotateLeft = (controls as unknown as { _rotateLeft(angle: number): void })._rotateLeft.bind(controls)
const orbitRotateUp = (controls as unknown as { _rotateUp(angle: number): void })._rotateUp.bind(controls)
;(controls as unknown as { _rotateLeft(angle: number): void })._rotateLeft = (angle: number) => orbitRotateLeft(invertHorizontal.checked ? -angle : angle)
;(controls as unknown as { _rotateUp(angle: number): void })._rotateUp = (angle: number) => orbitRotateUp(invertVertical.checked ? -angle : angle)
renderer.domElement.addEventListener('contextmenu', (event) => event.preventDefault())
renderer.domElement.addEventListener('webglcontextlost', (event) => log.error('webgl', 'context_lost', 'WebGL context lost', { statusMessage: (event as WebGLContextEvent).statusMessage }))
renderer.domElement.addEventListener('webglcontextrestored', () => log.info('webgl', 'context_restored', 'WebGL context restored'))
scene.add(new THREE.HemisphereLight(0xffffff, 0x6e7b8e, 2.4)); const light = new THREE.DirectionalLight(0xffffff, 2.2); light.position.set(3, 5, 4); scene.add(light)
const directionArrows = new THREE.Group(); directionArrows.visible = true
const axisArrowLength = 2
directionArrows.add(new THREE.ArrowHelper(new THREE.Vector3(1, 0, 0), new THREE.Vector3(), axisArrowLength, 0xe34a4a), new THREE.ArrowHelper(new THREE.Vector3(0, 1, 0), new THREE.Vector3(), axisArrowLength, 0x43a047), new THREE.ArrowHelper(new THREE.Vector3(0, 0, 1), new THREE.Vector3(), axisArrowLength, 0x4385d8))
for (const [axis, color] of [['X', 0xe34a4a], ['Y', 0x43a047], ['Z', 0x4385d8]] as const) {
  const canvas = document.createElement('canvas'); canvas.width = 64; canvas.height = 64
  const context = canvas.getContext('2d')!
  context.font = '600 44px sans-serif'; context.fillStyle = `#${color.toString(16).padStart(6, '0')}`; context.textAlign = 'center'; context.textBaseline = 'middle'
  context.fillText(axis, 32, 32)
  const texture = new THREE.CanvasTexture(canvas)
  const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: texture, depthTest: false }))
  sprite.scale.setScalar(0.38)
  const position = new THREE.Vector3(axis === 'X' ? axisArrowLength + 0.4 : 0, axis === 'Y' ? axisArrowLength + 0.4 : 0, axis === 'Z' ? axisArrowLength + 0.4 : 0)
  sprite.position.copy(position)
  directionArrows.add(sprite)
}
scene.add(directionArrows)
let savedRoots: SavedRoots = {}
let assets: DirectoryHandleLike | undefined
let clientKind: ClientKind | undefined
type ClientInfo = { appId: string; environment: string; branch: string; channel: string; version: string; buildNumber: string; commitHash: string }
let clientInfo: ClientInfo | undefined
let neteaseDispose: (() => void) | undefined
let meshIcons: Promise<MeshIconIndex | null> | undefined
let meshIconPaths: Set<string> | undefined
let modelIconRequest = 0
let entries: MeshEntry[] = []; let shownEntries: MeshEntry[] = []; let objectEntries: ObjectEntry[] = []; let materialResolver: MaterialResolver | undefined; let selectedEntry: MeshEntry | undefined; let renderedEntry: MeshEntry | undefined; let coloredEntry: MeshEntry | undefined; let current: THREE.Mesh | undefined; let currentData: MeshData | undefined; let currentTexture: THREE.Texture | undefined; let colorAbort: AbortController | undefined; let colorRequest = 0; let renderRequest = 0; let mode: ViewMode = window.innerWidth < 1100 ? 'triple-y' : 'triple-x'
let comparisonScenes: THREE.Scene[] = []
let pendingTextureFrame: { request: number; path: string; started: number; renderStarted: boolean } | undefined
const operationGate = new OperationGate()
let indexSource: 'choose' | 'restore' | 'startup' | undefined
let notificationTimer: number | undefined
let selectedFileInfo: FileInfo | undefined
let currentGeometryInfo: GeometryInfo | undefined
let currentMaterialInfo: MaterialInfo | undefined
let currentMaterialStatus = '等待渲染'
let detailSummaryText = '已选择，等待渲染'
let modelTransitionStage: string | undefined
type DetailKey = 'package' | 'directory' | 'format' | 'size' | 'modified' | 'relativePath' | 'browserPath' | 'version' | 'animated' | 'vertices' | 'faces' | 'uvs' | 'materialStatus' | 'materialSource' | 'shader' | 'texture' | 'texturePath'
const detailLabels: Record<DetailKey, string> = {
  package: '资源包', directory: '资源目录', format: '文件格式', size: '文件大小', modified: '修改时间',
  relativePath: '资源相对路径', browserPath: '浏览器路径', version: '模型版本', animated: '动画数据',
  vertices: '顶点', faces: '三角面', uvs: 'UV', materialStatus: '材质状态', materialSource: '材质来源', shader: '着色器',
  texture: '贴图', texturePath: '贴图路径',
}
let detailValues = new Map<DetailKey, string>()
const PAGE_SIZES = [10, 20, 50, 100, 200]
const storedPageSize = Number(localStorage.getItem('sky-model-viewer-page-size'))
let pageSize = PAGE_SIZES.includes(storedPageSize) ? storedPageSize : 100
let page = 1
pageSizeSelect.value = String(pageSize)
initIconPanel(
  () => assets && clientKind ? { assets, kind: clientKind } : undefined,
  (entry) => openIconModel(entry),
)

function clientLabel(kind: ClientKind): string {
  return kind === 'netease' ? '网易国服' : 'TGC国际服'
}

function activeRootName(): string {
  return (clientKind && savedRoots[clientKind]?.name) || 'Sky 安装目录'
}

async function loadClientInfo(root: FileSystemDirectoryHandle): Promise<ClientInfo | undefined> {
  try {
    const data = await root.getDirectoryHandle('data')
    const file = await (await data.getFileHandle('AppInfo.tgc')).getFile()
    const text = await file.text()
    const lines = text.split(/\r?\n/).map((line) => line.trim())
    const commitHash = lines.find((line) => /^[0-9a-f]{40}$/i.test(line)) ?? ''
    return {
      appId: lines[0] ?? '',
      environment: lines[1] ?? '',
      branch: lines[2] ?? '',
      channel: lines[3] ?? '',
      version: lines[4] ?? '',
      buildNumber: lines[5] ?? '',
      commitHash,
    }
  } catch {
    return undefined
  }
}

function updateClientBadge(kind?: ClientKind) {
  if (kind) {
    clientBadge.textContent = kind === 'netease' ? '🏮 网易国服' : '🌍 TGC国际服'
    clientBadge.dataset.kind = kind
    return
  }
  const hasSaved = Boolean(savedRoots.steam || savedRoots.netease)
  clientBadge.textContent = hasSaved ? '⏳ 未加载' : '❔ 未选择'
  clientBadge.dataset.kind = hasSaved ? 'idle' : 'none'
}

function updateSavedSummary() {
  if (clientKind) {
    install.textContent = '已选择'
    return
  }
  const saved = [
    savedRoots.steam ? 'TGC国际服' : '',
    savedRoots.netease ? '网易国服' : '',
  ].filter(Boolean)
  install.textContent = saved.length
    ? `已记住：${saved.join(' / ')}，可恢复`
    : '未选择 Sky 安装目录'
}

function showClientInfoPopover(anchor: HTMLElement) {
  const name = activeRootName()
  const root = clientKind && savedRoots[clientKind] ? savedRoots[clientKind] : undefined
  const label = root ? `${clientLabel(clientKind!)} · ${name}` : '未选择 Sky 安装目录'
  const rows = clientInfo ? [
    ['游戏版本', clientInfo.version],
    ['构建号', clientInfo.buildNumber],
    ['分支', clientInfo.branch],
    ['渠道', clientInfo.channel],
    ['环境', clientInfo.environment],
    ['AppId', clientInfo.appId],
  ].filter(([, value]) => value).map(([key, value]) => `<div class="info-row"><span>${escapeHtml(key)}</span><strong>${escapeHtml(value)}</strong></div>`).join('')
    : ''
  const commit = clientInfo?.commitHash ? `<div class="info-commit">Commit ${clientInfo.commitHash.slice(0, 12)}</div>` : ''
  const popup = document.createElement('div')
  popup.className = 'install-path-popover'
  popup.setAttribute('role', 'dialog')
  popup.innerHTML = `
    <strong>${escapeHtml(label)}</strong>
    ${rows}
    ${commit}
    <p>浏览器出于安全限制不提供完整绝对路径，请使用 WinUI 桌面版查看与打开目录。</p>
    <button id="client-info-copy" type="button">📋 复制目录名</button>
  `
  document.body.append(popup)
  const rect = anchor.getBoundingClientRect()
  popup.style.top = `${rect.bottom + 6}px`
  popup.style.left = `${Math.max(8, rect.left)}px`

  const close = () => popup.remove()
  popup.querySelector('#client-info-copy')!.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(name)
    } catch { /* ignore */ }
    close()
  })
  window.addEventListener('pointerdown', function handler(event) {
    if (!popup.contains(event.target as Node)) { close(); window.removeEventListener('pointerdown', handler) }
  })
}

function escapeHtml(value: string) {
  return value.replace(/[&<>"']/g, (character) => (
    { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[character]!
  ))
}

function updateRestoreButtons() {
  const busy = operationGate.current !== undefined
  const bind = (button: HTMLButtonElement, kind: ClientKind) => {
    const root = savedRoots[kind]
    button.disabled = busy || !root
    button.title = root ? `恢复 ${root.name}（${clientLabel(kind)}）` : `未记住${clientLabel(kind)}目录`
  }
  bind(restoreSteam, 'steam')
  bind(restoreNetease, 'netease')
}

function formatBytes(bytes: number) {
  if (bytes < 1024) return `${bytes.toLocaleString()} B`
  const units = ['KB', 'MB', 'GB']
  let value = bytes / 1024, unit = units[0]
  for (let index = 1; value >= 1024 && index < units.length; index++) { value /= 1024; unit = units[index] }
  return `${value.toLocaleString(undefined, { maximumFractionDigits: 2 })} ${unit}`
}

function renderDetails() {
  const loading = modelTransitionStage !== undefined
  modelInfo.hidden = !loading && detailValues.size === 0
  detailSummary.textContent = detailSummaryText
  copyInfoButton.disabled = selectedEntry === undefined || loading
  detailInfoHeader.hidden = loading
  detailLoadingHeader.hidden = !loading
  details.hidden = loading
  detailsLoading.hidden = !loading
  if (loading) return
  const nodes: HTMLElement[] = []
  for (const key of Object.keys(detailLabels) as DetailKey[]) {
    const value = detailValues.get(key)
    if (!value) continue
    const item = document.createElement('div')
    if (key === 'relativePath' || key === 'browserPath' || key === 'texturePath') item.className = 'detail-path'
    const label = document.createElement('dt'); label.textContent = detailLabels[key]
    const content = document.createElement('dd'); content.textContent = value; content.title = value
    item.append(label, content)
    nodes.push(item)
  }
  details.replaceChildren(...nodes)
}

function updateModelTransition(stage: string) {
  modelTransitionStage = stage
  selectionLoadingStage.textContent = stage
  detailLoadingStage.textContent = stage
  stageLoadingStage.textContent = stage
}

function beginModelTransition(stage: string) {
  updateModelTransition(stage)
  selectionInfo.hidden = true
  selectionLoading.hidden = false
  stageLoading.hidden = false
  renderDetails()
  updateBusyUi()
}

function endModelTransition() {
  modelTransitionStage = undefined
  selectionInfo.hidden = false
  selectionLoading.hidden = true
  stageLoading.hidden = true
  renderDetails()
  updateBusyUi()
}

function setDetails(values: Partial<Record<DetailKey, string>>, replace = false) {
  if (replace) detailValues = new Map()
  for (const [key, value] of Object.entries(values) as [DetailKey, string | undefined][]) {
    if (value) detailValues.set(key, value)
    else detailValues.delete(key)
  }
  renderDetails()
}

function showSelectedDetails(entry: MeshEntry) {
  const parts = entry.path.split('/')
  const packageName = parts[0] || '未知'
  const directory = parts.slice(1, -1).join('/') || '资源包根目录'
  const rootName = activeRootName()
  selectedFileInfo = undefined; currentGeometryInfo = undefined; currentMaterialInfo = undefined; currentMaterialStatus = '等待渲染'; detailSummaryText = '已选择，等待渲染'
  setDetails({
    package: packageName, directory, format: '.mesh', relativePath: entry.path, materialStatus: '等待渲染',
    browserPath: `${rootName}/data/assets/${entry.path}`,
  }, true)
  void entry.handle.getFile().then((file) => {
    if (selectedEntry !== entry) return
    selectedFileInfo = describeFile(file)
    setDetails({ size: formatBytes(file.size), modified: new Date(file.lastModified).toLocaleString('zh-CN') })
  }).catch(() => undefined)
}

function showMeshDetails(diagnostics: ReturnType<typeof meshDiagnostics>) {
  currentGeometryInfo = diagnostics
  detailSummaryText = `${diagnostics.vertices.toLocaleString()} 顶点 · ${diagnostics.faces.toLocaleString()} 三角面 · ${diagnostics.uvCount.toLocaleString()} UV`
  setDetails({
    version: diagnostics.version, animated: diagnostics.animated ? '包含' : '不包含',
    vertices: diagnostics.vertices.toLocaleString(), faces: diagnostics.faces.toLocaleString(), uvs: diagnostics.uvCount.toLocaleString(),
  })
}

function showMaterialDetails(resolved: ResolvedTexture) {
  currentMaterialStatus = '贴图已加载'
  currentMaterialInfo = {
    status: currentMaterialStatus, source: resolved.source, materialName: resolved.materialName, shader: resolved.shader,
    diffuseTexture: resolved.diffuseTex, imageSource: resolved.imageSource, textureRelativePath: resolved.relativePath,
    textureFile: describeFile(resolved.file),
  }
  detailSummaryText = `${detailSummaryText.split(' · 贴图')[0]} · 贴图已加载`
  setDetails({
    materialStatus: '贴图已加载', materialSource: resolved.source, shader: resolved.shader || '未声明', texture: resolved.diffuseTex,
    texturePath: resolved.relativePath,
  })
}

function describeFile(file: File): FileInfo {
  return { name: file.name, sizeBytes: file.size, type: file.type, lastModified: new Date(file.lastModified).toISOString() }
}

function rendererInfo(): RendererInfo {
  const context = renderer.getContext()
  const debug = context.getExtension('WEBGL_debug_renderer_info')
  return {
    api: context instanceof WebGL2RenderingContext ? 'WebGL 2.0' : 'WebGL 1.0',
    vendor: String(context.getParameter(debug?.UNMASKED_VENDOR_WEBGL ?? context.VENDOR)),
    adapter: String(context.getParameter(debug?.UNMASKED_RENDERER_WEBGL ?? context.RENDERER)),
    outputColorSpace: renderer.outputColorSpace,
    mode,
  }
}

function updateCopyInfoButton(copied = false) {
  copyInfoButton.replaceChildren(
    createIcon(copied ? Check : Copy, { width: 15, height: 15, 'aria-hidden': 'true' }),
    copied ? '已复制 JSON' : '复制模型信息',
  )
}

async function writeClipboard(value: string) {
  if (navigator.clipboard?.writeText) { await navigator.clipboard.writeText(value); return }
  const textarea = document.createElement('textarea'); textarea.value = value; textarea.style.position = 'fixed'; textarea.style.opacity = '0'; document.body.append(textarea); textarea.select()
  try { if (!document.execCommand('copy')) throw new Error('浏览器拒绝复制操作') } finally { textarea.remove() }
}

infoChevron.append(createIcon(ChevronRight, { width: 15, height: 15 }))
copyInfoButton.addEventListener('click', async (event) => {
  event.preventDefault()
  event.stopPropagation()
  if (!selectedEntry) return
  try {
    const json = JSON.stringify(buildModelInfo({
      rootName: activeRootName(), entryPath: selectedEntry.path, file: selectedFileInfo,
      geometry: currentGeometryInfo, material: currentMaterialInfo, materialStatus: currentMaterialStatus, renderer: rendererInfo(),
    }), null, 2)
    await writeClipboard(json); updateCopyInfoButton(true); window.setTimeout(() => updateCopyInfoButton(false), 1600)
    log.info('model', 'info_copied', 'Model information JSON copied', { path: selectedEntry.path })
  } catch (error) { log.error('model', 'copy_failed', 'Model information copy failed', { path: selectedEntry.path }, error) }
})
updateCopyInfoButton()
type ThemeMode = 'system' | 'light' | 'dark'
let themeMode = (localStorage.getItem('sky-model-viewer-theme') as ThemeMode | null) ?? 'system'
const systemTheme = matchMedia('(prefers-color-scheme: dark)')
function applyTheme() { const dark = themeMode === 'dark' || (themeMode === 'system' && systemTheme.matches); const background = new THREE.Color(dark ? 0x202124 : 0xf7f8fa); document.documentElement.dataset.theme = dark ? 'dark' : 'light'; themeButton.textContent = themeMode === 'system' ? '🖥️ 跟随系统' : themeMode === 'light' ? '☀️ 浅色模式' : '🌙 深色模式'; scene.background = background; comparisonScenes.forEach((item) => { item.background = background }) }
themeButton.addEventListener('click', () => { themeMode = themeMode === 'system' ? 'light' : themeMode === 'light' ? 'dark' : 'system'; localStorage.setItem('sky-model-viewer-theme', themeMode); applyTheme() })
systemTheme.addEventListener('change', () => { if (themeMode === 'system') applyTheme() }); applyTheme()
type FontMode = 'design' | 'system'
let fontMode = (localStorage.getItem('sky-model-viewer-font') as FontMode | null) ?? 'design'
function applyFont() { document.documentElement.dataset.font = fontMode; fontButton.textContent = fontMode === 'design' ? '🔤 设计字体' : '🔤 系统字体' }
fontButton.addEventListener('click', () => { fontMode = fontMode === 'design' ? 'system' : 'design'; localStorage.setItem('sky-model-viewer-font', fontMode); applyFont() })
applyFont()
showArrows.checked = true
showArrows.addEventListener('change', () => { directionArrows.visible = showArrows.checked && current !== undefined })
invertHorizontal.checked = localStorage.getItem('sky-model-viewer-invert-h') === 'true'
invertVertical.checked = localStorage.getItem('sky-model-viewer-invert-v') === 'true'
invertHorizontal.addEventListener('change', () => localStorage.setItem('sky-model-viewer-invert-h', String(invertHorizontal.checked)))
invertVertical.addEventListener('change', () => localStorage.setItem('sky-model-viewer-invert-v', String(invertVertical.checked)))
autoLoad.checked = localStorage.getItem('sky-model-viewer-auto-load') !== 'false'
autoLoad.addEventListener('change', () => localStorage.setItem('sky-model-viewer-auto-load', String(autoLoad.checked)))
autoRender.checked = localStorage.getItem('sky-model-viewer-auto-render') !== 'false'
autoRender.addEventListener('change', () => localStorage.setItem('sky-model-viewer-auto-render', String(autoRender.checked)))

type NotificationSeverity = 'progress' | 'success' | 'warning' | 'error'

function createSpinner() {
  const spinner = document.createElement('span')
  spinner.className = 'spinner'
  spinner.setAttribute('aria-hidden', 'true')
  return spinner
}

function hideNotification() {
  if (notificationTimer !== undefined) window.clearTimeout(notificationTimer)
  notificationTimer = undefined
  notification.classList.remove('is-visible')
  const version = ++notificationVersion
  window.setTimeout(() => { if (version === notificationVersion) notification.hidden = true }, 180)
}

let notificationVersion = 0
function showNotification(message: string, severity: NotificationSeverity) {
  if (notificationTimer !== undefined) window.clearTimeout(notificationTimer)
  notificationTimer = undefined
  notificationVersion++
  notification.className = `notification ${severity}`
  notification.replaceChildren()
  notification.setAttribute('role', severity === 'error' ? 'alert' : 'status')
  if (severity === 'progress') notification.append(createSpinner())
  else notification.append(createIcon(severity === 'success' ? Check : X, { width: 16, height: 16, 'aria-hidden': 'true' }))
  const text = document.createElement('span'); text.textContent = message; notification.append(text)
  if (severity === 'warning' || severity === 'error') {
    const close = document.createElement('button'); close.type = 'button'; close.className = 'notification-close'; close.setAttribute('aria-label', '关闭通知')
    close.append(createIcon(X, { width: 15, height: 15, 'aria-hidden': 'true' }))
    close.addEventListener('click', hideNotification)
    notification.append(close)
  }
  notification.hidden = false
  requestAnimationFrame(() => notification.classList.add('is-visible'))
  if (severity !== 'progress') notificationTimer = window.setTimeout(hideNotification, 5000)
}

function updateHeaderAction(button: HTMLButtonElement, busy: boolean, label: string) {
  button.replaceChildren()
  if (busy) button.append(createSpinner(), '⏳ 正在索引...')
  else button.append(label)
}

function updateRenderButton(loading: boolean) {
  const label = document.createElement('span'); label.textContent = loading ? '正在渲染...' : '渲染选中模型'
  renderButton.replaceChildren()
  if (loading) renderButton.append(createSpinner())
  renderButton.append(label)
  if (!loading) {
    const shortcut = document.createElement('kbd'); shortcut.className = 'shortcut'; shortcut.append('Enter', createIcon(CornerDownLeft, { width: 13, height: 13, 'aria-hidden': 'true' })); renderButton.append(shortcut)
  }
}

function updateBusyUi() {
  const active = operationGate.current
  const busy = active !== undefined
  const indexing = active?.kind === 'index'
  const loadingModel = active?.kind === 'render'
  const loadingColor = active?.kind === 'color'
  choose.disabled = busy
  indexButton.disabled = busy || !clientKind
  updateRestoreButtons()
  filter.disabled = busy || entries.length === 0
  list.toggleAttribute('inert', busy)
  list.setAttribute('aria-busy', String(busy))
  renderButton.disabled = busy || !selectedEntry
  clearButton.disabled = busy || !selectedEntry
  for (const button of modeButtons) button.disabled = loadingModel || loadingColor
  modeBusy.classList.toggle('is-active', loadingColor)
  updateHeaderAction(choose, indexing && indexSource === 'choose', '📁 选择 Sky 安装目录')
  updateRenderButton(loadingModel)
  if (indexing) install.textContent = '⏳ 正在加载...'
  else if (clientKind) install.textContent = '已选择'
}

function beginOperation(kind: OperationKind, message: string, source?: 'choose' | 'restore' | 'startup') {
  const token = operationGate.begin(kind)
  indexSource = kind === 'index' ? source : undefined
  updateBusyUi()
  showNotification(message, 'progress')
  return token
}

function updateOperation(token: OperationToken, message: string) {
  if (!operationGate.isCurrent(token)) return
  showNotification(message, 'progress')
}

function completeOperation(token: OperationToken, message: string, severity: Exclude<NotificationSeverity, 'progress'>) {
  if (!operationGate.finish(token)) return false
  indexSource = undefined
  updateBusyUi()
  showNotification(message, severity)
  return true
}

function nextAnimationFrame() { return new Promise<void>((resolve) => requestAnimationFrame(() => resolve())) }

updateBusyUi()
clearButton.append(createIcon(Eraser, { width: 16, height: 16, 'aria-hidden': 'true' }), '清空选择与预览')
function frame() {
  controls.update()
  const textureFrame = pendingTextureFrame
  if (textureFrame && !textureFrame.renderStarted) {
    textureFrame.renderStarted = true
    const context = renderer.getContext()
    const debugRenderer = context.getExtension('WEBGL_debug_renderer_info')
    log.info('webgl', 'texture_first_frame_begin', 'Submitting the first frame with the new color texture', {
      request: textureFrame.request,
      path: textureFrame.path,
      webglVersion: context.getParameter(context.VERSION),
      renderer: debugRenderer ? context.getParameter(debugRenderer.UNMASKED_RENDERER_WEBGL) : context.getParameter(context.RENDERER),
      textureCount: renderer.info.memory.textures,
    })
  }
  renderer.getSize(renderSize)
  const width = renderSize.x
  const height = renderSize.y
  if (mode === 'triple-x' || mode === 'triple-y') {
    const originalAspect = camera.aspect
    const originalZoom = camera.zoom
    renderer.setScissorTest(true)
    const viewports = comparisonViewports(width, height, mode)
    comparisonScenes.forEach((item, index) => {
      const viewport = viewports[index]!
      camera.aspect = viewport.width / viewport.height
      camera.zoom = mode === 'triple-x' ? originalZoom : originalZoom * 1.55
      camera.updateProjectionMatrix()
      renderer.setViewport(viewport.x, viewport.y, viewport.width, viewport.height)
      renderer.setScissor(viewport.x, viewport.y, viewport.width, viewport.height)
      renderer.render(item, camera)
    })
    camera.aspect = originalAspect
    camera.zoom = originalZoom
    camera.updateProjectionMatrix()
    renderer.setScissorTest(false)
  } else {
    camera.aspect = stage.clientWidth / Math.max(stage.clientHeight, 1)
    camera.updateProjectionMatrix()
  }

  renderer.setViewport(0, 0, width, height)
  renderer.setScissor(0, 0, width, height)
  if (mode !== 'triple-x' && mode !== 'triple-y') renderer.render(scene, camera)
  if (textureFrame && pendingTextureFrame === textureFrame) {
    pendingTextureFrame = undefined
    log.info('webgl', 'texture_first_frame_complete', 'First frame with the new color texture completed', {
      request: textureFrame.request,
      path: textureFrame.path,
      milliseconds: performance.now() - textureFrame.started,
      textureCount: renderer.info.memory.textures,
      renderCalls: renderer.info.render.calls,
    })
  }
  requestAnimationFrame(frame)
}
function resize() { renderer.setSize(stage.clientWidth, stage.clientHeight, false); camera.aspect = stage.clientWidth / Math.max(stage.clientHeight, 1); camera.updateProjectionMatrix() }
new ResizeObserver(resize).observe(stage); resize(); frame()

type IndexedEntry = ({ kind: 'mesh' } & MeshEntry) | ({ kind: 'object' } & ObjectEntry)
async function* walk(directory: DirectoryHandleLike, prefix = ''): AsyncGenerator<IndexedEntry> {
  for await (const [name, handle] of directory.entries()) {
    const path = prefix ? `${prefix}/${name}` : name
    if (handle.kind === 'directory') yield* walk(handle, path)
    else if (name.toLowerCase().endsWith('.mesh') && path.includes('Data')) yield { kind: 'mesh', path, handle }
    else if (name.toLowerCase() === 'objects.level.bin') yield { kind: 'object', path, handle }
  }
}
function openDirectoryDatabase(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open('sky-model-viewer', 1)
    request.onupgradeneeded = () => request.result.createObjectStore('settings')
    request.onsuccess = () => resolve(request.result)
    request.onerror = () => reject(request.error)
  })
}
function readSetting<T>(db: IDBDatabase, key: string): Promise<T | undefined> {
  return new Promise((resolve, reject) => {
    const request = db.transaction('settings').objectStore('settings').get(key)
    request.onsuccess = () => resolve(request.result as T | undefined)
    request.onerror = () => reject(request.error)
  })
}
async function readSavedRoots(): Promise<{ roots: SavedRoots; last?: ClientKind }> {
  const db = await openDirectoryDatabase()
  const [steam, netease, last] = await Promise.all([
    readSetting<FileSystemDirectoryHandle>(db, ROOT_KEYS.steam),
    readSetting<FileSystemDirectoryHandle>(db, ROOT_KEYS.netease),
    readSetting<string>(db, LAST_CLIENT_KEY),
  ])
  return { roots: { steam, netease }, last: isClientKind(last) ? last : undefined }
}
async function saveRoot(kind: ClientKind, root: FileSystemDirectoryHandle) {
  const db = await openDirectoryDatabase()
  await new Promise<void>((resolve, reject) => {
    const transaction = db.transaction('settings', 'readwrite')
    transaction.objectStore('settings').put(root, ROOT_KEYS[kind])
    transaction.oncomplete = () => resolve()
    transaction.onerror = () => reject(transaction.error)
  })
}
async function saveLastClient(kind: ClientKind) {
  const db = await openDirectoryDatabase()
  await new Promise<void>((resolve, reject) => {
    const transaction = db.transaction('settings', 'readwrite')
    transaction.objectStore('settings').put(kind, LAST_CLIENT_KEY)
    transaction.oncomplete = () => resolve()
    transaction.onerror = () => reject(transaction.error)
  })
}
async function indexRoot(root: FileSystemDirectoryHandle, source: 'choose' | 'restore' | 'startup', knownKind?: ClientKind) {
  const started = performance.now()
  const operation = beginOperation('index', '正在索引 Sky 资源...', source)
  try {
    progress.textContent = '正在索引...'
    await nextAnimationFrame()
    const kind = knownKind ?? await detectClient(root)
    neteaseDispose?.(); neteaseDispose = undefined
    let assetsDir: DirectoryHandleLike
    if (kind === 'netease') {
      const created = await createNeteaseAssets(root)
      assetsDir = created.assets
      neteaseDispose = created.dispose
    } else {
      const data = await root.getDirectoryHandle('data')
      assetsDir = asDirectory(await data.getDirectoryHandle('assets'))
    }
    assets = assetsDir
    clientKind = kind
    clientInfo = await loadClientInfo(root).catch(() => undefined)
    meshIconPaths = undefined
    onlyIcons.disabled = true
    resetMeshIconCache()
    meshIcons = getMeshIconIndex({ assets: assetsDir, kind }).catch(() => null)
    clearSelection(true)
    materialResolver?.dispose(); materialResolver = undefined; entries = []; objectEntries = []
    let visited = 0
    for await (const entry of walk(assetsDir)) {
      if (entry.kind === 'mesh') entries.push(entry)
      else objectEntries.push(entry)
      visited++
      if (visited % 250 === 0) {
        const message = `已发现 ${entries.length.toLocaleString()} 个模型`
        progress.textContent = message
        updateOperation(operation, message)
        await nextAnimationFrame()
      }
    }
    entries.sort((a, b) => a.path.localeCompare(b.path)); objectEntries.sort((a, b) => a.path.localeCompare(b.path))
    materialResolver = new MaterialResolver(assetsDir, objectEntries)
    updateRestoreButtons()
    updateSavedSummary()
    updateClientBadge(kind)
    filter.value = ''
    page = 1
    renderList()
    void buildMeshIconSet()
    progress.textContent = ''
    log.info('assets', 'index_complete', 'Sky assets indexed', { root: root.name, kind, meshes: entries.length, objectFiles: objectEntries.length, milliseconds: performance.now() - started })
    completeOperation(operation, `已索引 ${entries.length.toLocaleString()} 个模型`, 'success')
  } catch (error) {
    const message = error instanceof DOMException && error.name === 'AbortError' ? '索引已取消' : '请选择包含 Sky.exe 以及 data/assets（国际服）或 pak/initial.pak（网易国服）的目录'
    progress.textContent = message
    log.error('assets', 'index_failed', 'Sky asset indexing failed', { root: root.name }, error)
    completeOperation(operation, message, 'error')
  }
}
choose.addEventListener('click', async () => {
  if (operationGate.current) return
  try {
    const root = await window.showDirectoryPicker({ mode: 'read' })
    await root.getFileHandle('Sky.exe')
    const kind = await detectClient(root)
    savedRoots[kind] = root
    await saveRoot(kind, root)
    updateRestoreButtons()
    updateSavedSummary()
    await indexRoot(root, 'choose', kind)
    await saveLastClient(kind).catch(() => undefined)
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') return
    progress.textContent = '请选择包含 Sky.exe 以及 data/assets 或 pak/initial.pak 的目录'
    showNotification(progress.textContent, 'error')
  }
})
indexButton.addEventListener('click', async () => {
  if (operationGate.current) return
  if (!clientKind || !savedRoots[clientKind]) {
    showNotification('请先选择 Sky 安装目录', 'warning')
    return
  }
  await indexRoot(savedRoots[clientKind]!, 'restore', clientKind)
})
restoreSteam.addEventListener('click', () => {
  if (!operationGate.current) void restoreSavedRoot('steam', true)
})
restoreNetease.addEventListener('click', () => {
  if (!operationGate.current) void restoreSavedRoot('netease', true)
})
async function restoreSavedRoot(kind: ClientKind, requestAccess: boolean) {
  const root = savedRoots[kind]
  const label = clientLabel(kind)
  if (!root) {
    showNotification(`未记住${label}目录`, 'warning')
    return
  }
  try {
    const permission = await root.queryPermission({ mode: 'read' })
    if (permission !== 'granted' && (!requestAccess || await root.requestPermission({ mode: 'read' }) !== 'granted')) {
      install.textContent = `已记住${label}目录，点击恢复以授权`
      showNotification(`需要授权才能恢复${label}目录`, 'warning')
      return
    }
    await root.getFileHandle('Sky.exe')
    const detected = await detectClient(root)
    if (detected !== kind) {
      showNotification(`该目录检测为${clientLabel(detected)}，请使用对应恢复按钮`, 'error')
      return
    }
    await indexRoot(root, requestAccess ? 'restore' : 'startup', kind)
    await saveLastClient(kind).catch(() => undefined)
  } catch {
    install.textContent = `${label}目录不可用，请重新选择`
    showNotification(`${label}目录不可用，请重新选择`, 'error')
  }
}
void readSavedRoots().then(async ({ roots, last }) => {
  savedRoots = roots
  updateRestoreButtons()
  updateClientBadge()
  updateSavedSummary()
  const autoKind = pickAutoLoad(roots, last, autoLoad.checked)
  if (autoKind) await restoreSavedRoot(autoKind, false)
  updateBusyUi()
}).catch(() => undefined)
const meshIconTargets = new WeakMap<HTMLElement, MeshEntry>()
const meshIconObserver = typeof IntersectionObserver === 'undefined'
  ? undefined
  : new IntersectionObserver((items, observer) => {
      for (const item of items) {
        if (!item.isIntersecting) continue
        observer.unobserve(item.target)
        const entry = meshIconTargets.get(item.target as HTMLElement)
        if (entry) void fillMeshIcon(item.target as HTMLElement, entry)
      }
    }, { root: list, rootMargin: '80px' })

async function fillMeshIcon(element: HTMLElement, entry: MeshEntry) {
  const index = await meshIcons
  if (!index) {
    element.textContent = '❓'
    return
  }
  const outfit = index.lookup(entry.path.split('/').at(-1)!)
  if (!outfit) {
    element.textContent = '❓'
    return
  }
  const canvas = await renderMeshIcon(index, outfit.icon, 40)
  if (!canvas) {
    element.textContent = '❓'
    return
  }
  element.replaceChildren(canvas)
}

function scheduleMeshIcon(element: HTMLElement, entry: MeshEntry) {
  meshIconTargets.set(element, entry)
  if (meshIconObserver) meshIconObserver.observe(element)
  else void fillMeshIcon(element, entry)
}

async function updateModelIcon(entry?: MeshEntry) {
  const current = ++modelIconRequest
  modelIcon.textContent = '❓'
  if (!entry || !meshIcons) return
  const index = await meshIcons
  if (current !== modelIconRequest || !index) return
  const outfit = index.lookup(entry.path.split('/').at(-1)!)
  if (!outfit) return
  const canvas = await renderMeshIcon(index, outfit.icon, 44)
  if (current !== modelIconRequest || !canvas) return
  modelIcon.replaceChildren(canvas)
}

function openIconModel(entry: OutfitEntry) {
  if (operationGate.current) return
  const mesh = findMeshEntry(entries, entry)
  if (!mesh) {
    showNotification(`没有找到 ${entry.name} 对应的模型文件`, 'error')
    return
  }
  const button = [...list.querySelectorAll<HTMLButtonElement>('.mesh')]
    .find((item) => item.dataset.path === mesh.path)
  const alreadySelected = selectedEntry === mesh
  select(mesh, button)
  if (!autoRender.checked || alreadySelected) void load(mesh)
}

function pageSequence(current: number, total: number): Array<number | '…'> {
  if (total <= 7) return Array.from({ length: total }, (_, index) => index + 1)
  const pages = new Set([1, total, current - 1, current, current + 1])
  if (current <= 2) pages.add(2).add(3)
  if (current >= total - 2) pages.add(total - 1).add(total - 2).add(total - 3)
  const sorted = [...pages].filter((value) => value >= 1 && value <= total).sort((a, b) => a - b)
  const result: Array<number | '…'> = []
  let previous = 0
  for (const value of sorted) {
    if (previous && value - previous > 1) result.push('…')
    result.push(value)
    previous = value
  }
  return result
}

function pageButton(label: string, target: number, disabled = false, active = false): HTMLButtonElement {
  const button = document.createElement('button')
  button.type = 'button'
  button.className = `page-btn${active ? ' active' : ''}`
  button.textContent = label
  button.disabled = disabled
  if (active) button.setAttribute('aria-current', 'page')
  button.addEventListener('click', () => {
    page = target
    renderList()
    list.scrollTop = 0
  })
  return button
}

function renderPagination(totalPages: number, total: number) {
  for (const target of [paginationTop, paginationBottom]) {
    target.replaceChildren()
    if (total === 0) {
      target.hidden = true
      continue
    }
    target.hidden = false
    target.append(pageButton('上一页', page - 1, page <= 1))
    for (const item of pageSequence(page, totalPages)) {
      if (item === '…') {
        const gap = document.createElement('span')
        gap.className = 'page-gap'
        gap.textContent = '…'
        target.append(gap)
      } else {
        target.append(pageButton(String(item), item, false, item === page))
      }
    }
    target.append(pageButton('下一页', page + 1, page >= totalPages))
  }
}

function renderList() {
  const query = filter.value.trim().toLowerCase()
  const base = query ? entries.filter((entry) => entry.path.toLowerCase().includes(query)) : entries
  const iconPaths = meshIconPaths
  const matches = onlyIcons.checked ? (iconPaths ? base.filter((entry) => iconPaths.has(entry.path)) : []) : base
  const totalPages = Math.max(1, Math.ceil(matches.length / pageSize))
  page = Math.min(Math.max(1, page), totalPages)
  const start = (page - 1) * pageSize
  shownEntries = matches.slice(start, start + pageSize)
  const noun = onlyIcons.checked ? '个有图标模型' : '个模型'
  count.textContent = matches.length
    ? `第 ${page} / ${totalPages} 页 · 共 ${matches.length.toLocaleString()} ${noun}`
    : `0 ${noun}`
  renderPagination(totalPages, matches.length)
  meshIconObserver?.disconnect()
  list.replaceChildren(...shownEntries.map((entry) => {
    const button = document.createElement('button')
    button.className = `mesh${entry === selectedEntry ? ' selected' : ''}`
    button.dataset.path = entry.path
    const icon = document.createElement('span')
    icon.className = 'mesh-icon'
    icon.textContent = '❓'
    const body = document.createElement('span')
    body.className = 'mesh-body'
    const name = document.createElement('strong')
    name.textContent = entry.path.split('/').pop()!.replace(/\.mesh$/i, '')
    const path = document.createElement('span')
    path.textContent = entry.path
    body.append(name, path)
    button.append(icon, body)
    button.addEventListener('click', () => select(entry, button))
    scheduleMeshIcon(icon, entry)
    return button
  }))
}
filter.addEventListener('input', () => { page = 1; renderList() })
onlyIcons.checked = localStorage.getItem('sky-model-viewer-only-icons') === 'true'
onlyIcons.addEventListener('change', () => { localStorage.setItem('sky-model-viewer-only-icons', String(onlyIcons.checked)); page = 1; renderList() })
pageSizeSelect.addEventListener('change', () => {
  const next = Number(pageSizeSelect.value)
  if (!PAGE_SIZES.includes(next)) return
  pageSize = next
  page = 1
  localStorage.setItem('sky-model-viewer-page-size', String(next))
  renderList()
})

async function buildMeshIconSet() {
  const index = await meshIcons
  if (!index) {
    meshIconPaths = undefined
    onlyIcons.disabled = true
    onlyIcons.checked = false
    renderList()
    return
  }
  const paths = new Set<string>()
  for (const entry of entries) {
    const outfit = index.lookup(entry.path.split('/').at(-1)!)
    if (outfit && index.library.supports(outfit.icon)) paths.add(entry.path)
  }
  meshIconPaths = paths
  onlyIcons.disabled = false
  if (onlyIcons.checked) renderList()
}
function select(entry: MeshEntry, selected?: HTMLButtonElement) {
  if (operationGate.current) return
  const changed = selectedEntry !== entry
  document.querySelector('.mesh.selected')?.classList.remove('selected'); selected?.classList.add('selected'); selectedEntry = entry; title.textContent = entry.path.split('/').pop()!.replace(/\.mesh$/i, ''); meta.textContent = '已选择，等待渲染'; showSelectedDetails(entry); updateBusyUi(); void updateModelIcon(entry)
  if (changed && autoRender.checked) renderSelection()
}
function renderSelection() { if (selectedEntry && !operationGate.current) void load(selectedEntry) }
renderButton.addEventListener('click', renderSelection)
clearButton.addEventListener('click', () => clearSelection())
document.addEventListener('keydown', (event) => {
  const target = event.target as HTMLElement | null
  if (target?.closest('input, textarea, select, [contenteditable="true"]')) return
  if (operationGate.current) return
  if (event.key === 'Enter') {
    if (event.repeat || event.isComposing || event.ctrlKey || event.altKey || event.metaKey || event.shiftKey || renderButton.disabled || target?.closest('button')) return
    event.preventDefault(); renderSelection(); return
  }
  const action = shortcutAction(event)
  if (!action || target?.closest('button:not(.mesh)')) return
  if (action.kind === 'selection') {
    const index = stepIndex(selectedEntry ? shownEntries.indexOf(selectedEntry) : -1, shownEntries.length, action.direction)
    if (index < 0) return
    const button = list.querySelectorAll<HTMLButtonElement>('.mesh')[index]
    if (!button) return
    event.preventDefault(); select(shownEntries[index]!, button); button.focus({ preventScroll: true }); button.scrollIntoView({ block: 'nearest' }); return
  }
  event.preventDefault(); setMode(stepMode(mode, action.direction))
})
async function load(entry: MeshEntry) {
  const request = ++renderRequest, started = performance.now(); colorAbort?.abort(); colorAbort = undefined; colorRequest++
  const operation = beginOperation('render', `正在加载 ${entry.path.split('/').pop()!.replace(/\.mesh$/i, '')}...`)
  beginModelTransition('正在读取模型...')
  log.info('mesh', 'load_begin', 'Starting model load', { request, path: entry.path })
  try {
    await nextAnimationFrame()
    const file = await entry.handle.getFile()
    log.debug('mesh', 'file_read_begin', 'Reading model file', { request, path: entry.path, bytes: file.size })
    selectedFileInfo = describeFile(file)
    const buffer = await file.arrayBuffer()
    updateModelTransition('正在解析模型...')
    updateOperation(operation, '正在解析模型...')
    await nextAnimationFrame()
    const mesh = parseMesh(buffer)
    log.debug('mesh', 'file_parse_complete', 'Model file parsed', { request, path: entry.path, milliseconds: performance.now() - started })
    if (request !== renderRequest) return
    show(mesh, entry)
    const diagnostics = meshDiagnostics(mesh)
    showMeshDetails(diagnostics)
    setDetails({ size: formatBytes(file.size), modified: new Date(file.lastModified).toLocaleString('zh-CN') })
    log.info('mesh', 'parse_complete', 'Mesh parsed', { path: entry.path, bytes: file.size, milliseconds: performance.now() - started, ...diagnostics })
    meta.textContent = `${diagnostics.vertices.toLocaleString()} 顶点，${diagnostics.faces.toLocaleString()} 面`
    empty.hidden = true
    let colorLoaded = true
    if (mode === 'color' || mode === 'triple-x' || mode === 'triple-y') {
      updateModelTransition('正在读取贴图...')
      updateOperation(operation, '正在读取贴图...')
      colorLoaded = await applyColor(entry, operation)
    }
    if (request !== renderRequest) return
    endModelTransition()
    const message = colorLoaded ? `已加载 ${entry.path.split('/').pop()!.replace(/\.mesh$/i, '')}` : '模型已加载，贴图不可用'
    completeOperation(operation, message, colorLoaded ? 'success' : 'warning')
  } catch (error) {
    if (request !== renderRequest || error instanceof DOMException && error.name === 'AbortError') return
    const message = error instanceof Error ? error.message : '模型解析失败'
    meta.textContent = message
    log.error('mesh', 'render_failed', 'Mesh rendering failed', { path: entry.path }, error)
    completeOperation(operation, `加载失败: ${message}`, 'error')
  } finally {
    if (request === renderRequest) endModelTransition()
  }
}

function clearRenderedScene() {
  disposeComparisonScenes()
  if (current) {
    scene.remove(current)
    current.geometry.dispose()
    ;(current.material as THREE.Material).dispose()
  }
  currentTexture?.dispose()
  current = undefined
  currentData = undefined
  currentTexture = undefined
  renderedEntry = undefined
  coloredEntry = undefined
  directionArrows.visible = false
}

function show(data: MeshData, entry: MeshEntry) {
  colorAbort?.abort(); colorAbort = undefined; colorRequest++; clearRenderedScene(); currentData = data; renderedEntry = entry
  const geometry = new THREE.BufferGeometry(); geometry.setAttribute('position', new THREE.BufferAttribute(data.positions, 3)); geometry.setAttribute('uv', new THREE.BufferAttribute(data.uvs, 2)); geometry.setIndex(new THREE.BufferAttribute(data.indices, 1)); geometry.computeVertexNormals(); geometry.computeBoundingSphere()
  current = new THREE.Mesh(geometry, materialForMode()); scene.add(current)
  const sphere = geometry.boundingSphere!; const coordinateScale = Math.max(sphere.radius * 0.4, 0.01); directionArrows.scale.setScalar(coordinateScale); directionArrows.visible = showArrows.checked; controls.target.copy(sphere.center); camera.position.copy(sphere.center).addScalar(sphere.radius * 1.7); camera.near = Math.max(0.001, sphere.radius / 1000); camera.far = Math.max(100, sphere.radius * 20); camera.updateProjectionMatrix(); controls.update(); updateComparisonScenes()
}
function materialForMode(style: 'white' | 'color' | 'wire' = mode === 'triple-x' || mode === 'triple-y' ? 'white' : mode) { return new THREE.MeshStandardMaterial({ color: style === 'white' ? 0xe6e9ef : 0xffffff, map: style === 'color' ? currentTexture ?? null : null, roughness: 0.72, metalness: 0.03, wireframe: style === 'wire', side: THREE.DoubleSide }) }
function disposeComparisonScenes() { comparisonScenes.forEach((item) => item.children.forEach((child) => { if (child instanceof THREE.Mesh) (child.material as THREE.Material).dispose() })); comparisonScenes = [] }
function updateComparisonScenes() { disposeComparisonScenes(); if (!current || !currentData) return; for (const style of ['white', 'color', 'wire'] as const) { const item = new THREE.Scene(); item.background = scene.background; item.add(new THREE.HemisphereLight(0xffffff, 0x6e7b8e, 2.4)); const lamp = new THREE.DirectionalLight(0xffffff, 2.2); lamp.position.set(3, 5, 4); item.add(lamp, new THREE.Mesh(current.geometry, materialForMode(style)), directionArrows.clone()); comparisonScenes.push(item) } }
function updateMaterial() {
  if (!current) return
  const started = performance.now()
  log.debug('material', 'apply_begin', 'Applying material to render scenes', { mode, hasTexture: currentTexture !== undefined })
  const old = current.material as THREE.Material
  current.material = materialForMode()
  old.dispose()
  updateComparisonScenes()
  log.debug('material', 'apply_complete', 'Material applied to render scenes', { mode, comparisonScenes: comparisonScenes.length, milliseconds: performance.now() - started })
}
function setMode(nextMode: ViewMode) {
  if (operationGate.current) return
  mode = nextMode; document.querySelector('.modes .active')?.classList.remove('active'); document.querySelector<HTMLButtonElement>(`[data-mode="${mode}"]`)?.classList.add('active'); stage.dataset.layout = mode; updateMaterial(); if ((mode === 'color' || mode === 'triple-x' || mode === 'triple-y') && renderedEntry) void applyColor(renderedEntry); else { colorAbort?.abort(); colorAbort = undefined }
}
modeButtons.forEach((button) => button.addEventListener('click', () => setMode(button.dataset.mode as ViewMode)))

async function applyColor(entry: MeshEntry, parentOperation?: OperationToken) {
  if (!current || !currentData || !materialResolver || renderedEntry !== entry) return false
  if (coloredEntry === entry) return true
  const operation = parentOperation ?? beginOperation('color', '正在读取贴图...')
  const ownsOperation = parentOperation === undefined
  colorAbort?.abort(); const abort = new AbortController(); colorAbort = abort
  const request = ++colorRequest; currentMaterialStatus = '正在解析贴图材质'; meta.textContent = '正在读取贴图...'; setDetails({ materialStatus: currentMaterialStatus })
  log.info('material', 'color_begin', 'Starting color material load', { request, path: entry.path })
  try {
    const resolved = await materialResolver.resolveTexture(entry, { signal: abort.signal, onProgress: ({ current, total }) => {
      if (request !== colorRequest) return
      const message = `正在搜索对象材质 ${current.toLocaleString()} / ${total.toLocaleString()}...`
      meta.textContent = message
      updateOperation(operation, message)
      if (parentOperation) updateModelTransition(message)
    } })
    log.info('material', 'resolved', 'Material texture resolved', { path: entry.path, source: resolved.source, materialName: resolved.materialName, shader: resolved.shader, diffuseTex: resolved.diffuseTex, imageSource: resolved.imageSource, texturePath: resolved.relativePath, textureBytes: resolved.file.size })
    const texture = await textureFromFile(resolved.file, (message) => {
      if (request !== colorRequest || renderedEntry !== entry) return
      meta.textContent = message
      updateOperation(operation, message)
      if (parentOperation) updateModelTransition(message)
      log.debug('texture', 'progress', message, { request, path: entry.path, texturePath: resolved.relativePath })
    }, abort.signal)
    if (request !== colorRequest || renderedEntry !== entry) { texture.dispose(); return false }
    log.debug('material', 'texture_ready', 'Color texture is ready for material binding', { request, path: entry.path, texturePath: resolved.relativePath, textureType: texture.constructor.name })
    currentTexture?.dispose(); currentTexture = texture; coloredEntry = entry
    meta.textContent = '正在应用贴图材质...'
    pendingTextureFrame = { request, path: entry.path, started: performance.now(), renderStarted: false }
    updateMaterial()
    showMaterialDetails(resolved); meta.textContent = `${resolved.shader || resolved.source} · ${resolved.diffuseTex} · 贴图已加载`
    log.info('material', 'color_complete', 'Color material is ready for first-frame upload', { request, path: entry.path, texturePath: resolved.relativePath })
    if (ownsOperation) completeOperation(operation, '贴图已加载', 'success')
    return true
  } catch (error) {
    if (request !== colorRequest || error instanceof DOMException && error.name === 'AbortError') return false
    const message = error instanceof Error ? error.message : '贴图加载失败'
    currentMaterialStatus = message; currentMaterialInfo = undefined; updateMaterial(); meta.textContent = message; setDetails({ materialStatus: message, materialSource: undefined, shader: undefined, texture: undefined, texturePath: undefined }); log.error('texture', 'color_failed', 'Color texture loading failed', { path: entry.path }, error)
    if (ownsOperation) completeOperation(operation, message, 'warning')
    return false
  } finally { if (colorAbort === abort) colorAbort = undefined }
}

function clearSelection(force = false) {
  if (operationGate.current && !force) return
  renderRequest++
  colorRequest++
  colorAbort?.abort()
  colorAbort = undefined
  endModelTransition()
  clearRenderedScene()
  selectedFileInfo = undefined
  currentGeometryInfo = undefined
  currentMaterialInfo = undefined
  currentMaterialStatus = '等待渲染'
  detailSummaryText = '已选择，等待渲染'
  selectedEntry = undefined
  modelIconRequest += 1
  modelIcon.textContent = '❓'
  document.querySelector('.mesh.selected')?.classList.remove('selected')
  title.textContent = '未选择模型'
  meta.textContent = ''
  detailValues.clear()
  renderDetails()
  empty.hidden = false
  empty.textContent = '选择左侧模型后点击渲染'
  copyInfoButton.disabled = true
  updateCopyInfoButton(false)
  updateBusyUi()
}

window.addEventListener('pagehide', () => {
  materialResolver?.dispose()
}, { once: true })
