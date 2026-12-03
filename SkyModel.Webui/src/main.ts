import './style.css'
import '@free-fonts/lxgw-wenkai/lxgw-wenkai.css'
import * as THREE from 'three'
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js'
import { Check, ChevronRight, Copy, CornerDownLeft, Eraser, TriangleAlert, X, createElement as createIcon } from 'lucide'
import { initializeLogger, log } from './logger'
import { assetDisplayPath, buildModelInfo, meshCategory, type FileInfo, type GeometryInfo, type MaterialInfo, type RendererInfo } from './info'
import { shortcutAction, stepIndex, stepMode, type ViewMode } from './keys'
import { meshDiagnostics, type MeshData } from './mesh'
import { parseMeshInWorker } from './asset-tasks'
import { bindLoadingView, loadingChunk, yieldToPaint, type LoadingProgress } from './loading'
import { MaterialResolver, type MeshEntry, type ObjectEntry, type ResolvedTexture } from './material'
import { OperationGate, type OperationKind, type OperationToken } from './operation'
import { textureWithDescription } from './texture'
import { errorText, modelLoadFeedback, TextureLoadError, textureSummary, type TextureOutcome } from './model-feedback'
import { comparisonViewports, previewFitAspect } from './viewport'
import { createNeteaseAssets, detectClient } from './client/netease'
import { asDirectory, type ClientKind, type DirectoryHandleLike, type FileHandleLike } from './client/types'
import { LAST_CLIENT_KEY, ROOT_KEYS, isClientKind, pickAutoLoad, type SavedRoots } from './client/saved-roots'
import { initIconPanel } from './icons/panel'
import { renderPagination } from './pagination'
import { findMeshEntry, getMeshIconIndex, renderMeshIcon, resetMeshIconCache, type MeshIconIndex } from './icons/mesh'
import type { OutfitEntry } from './icons/atlas'
import { applyLocale, initLocale, languages, saveLocale, t, msg, formatMessage, type Message } from './i18n'
import { initAbout } from './about'
import { bindRenderSettings } from './render-settings'
import { createTexturePreview } from './render-preview'
import { loadBacklightMask, type BacklightMask } from './cloth-regions'
import { applyMeshProportions, previewFitDistance, previewFitRadius, previewViewDirection, proportionPresets, type PreviewProportions } from './preview-view'
import { bindPreviewView } from './preview-view-controls'

void initializeLogger()

const app = document.querySelector<HTMLDivElement>('#app')!
app.innerHTML = `
  <header>
    <div class="header-brand">
      <img class="brand-logo" src="${import.meta.env.BASE_URL}brand/sky-model-viewer-64.png" width="52" height="52" alt="">
      <div>
        <div class="brand-title">
          <h1>Sky Model Viewer</h1>
          <button id="about" class="client-info" type="button" aria-controls="about-popover" aria-haspopup="dialog" aria-expanded="false" data-i18n-attrs="title:shared.about;aria-label:shared.about">ℹ️ <span data-i18n="shared.aboutShort"></span></button>
          <button id="language" class="client-info" type="button" popovertarget="language-popover">🌐 Language</button>
          <div id="language-popover" class="install-path-popover language-popover" popover>
            ${Object.entries(languages).map(([id, label]) => `<button type="button" lang="${id}" data-locale="${id}" aria-pressed="false">${label}</button>`).join('')}
          </div>
        </div>
        <div class="brand-status"><p id="install"></p><button id="client-badge" class="client-badge" type="button" data-kind="none" aria-haspopup="dialog" data-i18n-attrs="title:shared.clientInfo" aria-live="polite"></button></div>
      </div>
    </div>
    <div class="header-actions">
      <button id="choose" class="primary"></button>
      <button id="index" class="theme" disabled>🔍 <span data-i18n="shared.index"></span></button>
      <button id="icons" class="theme"><span class="icons-idle" aria-hidden="true">🖼️</span><span class="spinner icons-busy" aria-hidden="true"></span> <span data-i18n="shared.icons"></span></button>
      <button id="font" class="theme"></button>
      <button id="theme" class="theme"></button>
    </div>
  </header>
  <div id="about-popover" class="install-path-popover about-popover" role="dialog" aria-labelledby="about-version" tabindex="-1" hidden>
    <strong id="about-version"></strong><p>WebUI · Three.js / WebGL</p>
    <p data-i18n="shared.disclaimer"></p>
    <div class="about-links">
      <a id="about-project"><img src="${import.meta.env.BASE_URL}about/github.svg" width="16" height="16" alt=""><span data-i18n="shared.project"></span></a>
      <a id="about-notice"><img src="${import.meta.env.BASE_URL}about/book.svg" width="16" height="16" alt=""><span data-i18n="shared.fullNotice"></span></a>
    </div>
    <button type="button" data-i18n="shared.close"></button>
  </div>
  <div id="notification-region" aria-live="polite" aria-atomic="true"><div id="notification" hidden></div></div>
  <main>
    <aside>
      <strong data-i18n="shared.resources"></strong>
      <div id="index-loading" class="loading-content" hidden><strong data-loading-title></strong><span data-loading-stage aria-live="polite"></span><progress max="100"></progress></div>
      <div class="restore-row">
        <button id="restore-steam" class="theme restore-btn" type="button" disabled></button>
        <button id="restore-netease" class="theme restore-btn" type="button" disabled></button>
      </div>
      <label class="toggle auto-load"><input id="auto-load" type="checkbox"><span></span>🔁 <b data-i18n="shared.autoLoad"></b></label>
      <label class="toggle auto-render"><input id="auto-render" type="checkbox"><span></span>⚡ <b data-i18n="shared.autoRender"></b></label>
      <label class="toggle only-icons"><input id="only-icons" type="checkbox" disabled><span></span>🖼️ <b data-i18n="shared.onlyIcons"></b></label>
      <div class="model-list-heading"><strong data-i18n="shared.models"></strong><span id="count"></span></div>
      <div class="model-search">
        <input id="filter" type="search" data-i18n-attrs="placeholder:shared.filter;aria-label:shared.filter" disabled>
        <div class="page-size-row">
          <label for="page-size" data-i18n="shared.perPage"></label>
          <select id="page-size">
            <option value="10">10</option>
            <option value="20">20</option>
            <option value="50">50</option>
            <option value="100" selected>100</option>
            <option value="200">200</option>
          </select>
        </div>
      </div>
      <div id="pagination-top" class="mesh-pagination"></div>
      <div id="list" aria-keyshortcuts="ArrowUp ArrowDown W S"></div>
      <div id="pagination-bottom" class="mesh-pagination"></div>
    </aside>
    <section>
      <div class="toolbar">
        <div class="preview-title-row">
          <div class="selection-heading">
            <div id="selection-info"><strong id="title"></strong><span id="meta" aria-live="polite"></span></div>
            <div id="selection-loading" hidden><span class="spinner" aria-hidden="true"></span><div><strong data-i18n="shared.switching"></strong><span id="selection-loading-stage"></span></div></div>
          </div>
          <button id="render-settings-toggle" class="theme" type="button" aria-controls="render-settings" aria-expanded="false" data-i18n="render.title"></button>
        </div>
        <div class="viewer-actions">
          <div class="modes" aria-keyshortcuts="A D">
            <button data-mode="white" data-i18n="shared.white"></button><button data-mode="color" data-i18n="shared.color"></button><button data-mode="wire" data-i18n="shared.wire"></button>
            <button data-mode="triple-x" class="active" data-i18n="shared.compareH"></button><button data-mode="triple-y" data-i18n="shared.compareV"></button>
          </div>
          <div class="render-actions">
            <button id="render" class="primary" aria-keyshortcuts="Enter" disabled></button>
            <button id="clear" class="theme clear-preview" data-i18n-attrs="title:shared.clearTip" disabled></button>
          </div>
        </div>
      </div>
      <div class="preview-workspace">
        <div id="stage" data-layout="triple-x"><div id="compare-labels"><span data-i18n="shared.white"></span><span data-i18n="shared.color"></span><span data-i18n="shared.wire"></span></div><div id="stage-loading" hidden><div class="loading-content"><strong data-loading-title></strong><span data-loading-stage aria-live="polite"></span><progress max="100"></progress></div></div><div id="stage-hint" data-i18n="shared.mouseHint"></div><p id="empty" data-i18n="shared.chooseModel"></p></div>
        <div id="render-settings" role="region" aria-labelledby="render-settings-title" inert>
          <div class="render-settings-header"><strong id="render-settings-title" data-i18n="render.title"></strong><button class="theme" type="button" data-render-close data-i18n="render.collapse"></button></div>
          <details class="render-settings-group">
            <summary data-i18n="render.proportions"></summary>
            <div class="render-settings-group-body">
              <p class="render-settings-hint" data-i18n="render.proportionHint"></p>
              <div class="render-presets-grid">
                <button class="theme" type="button" data-proportion-preset="default" data-i18n="render.proportionDefault"></button>
                <button class="theme" type="button" data-proportion-preset="original" data-i18n="render.proportionOriginal"></button>
              </div>
              <div data-preview-proportions></div>
            </div>
          </details>
          <details class="render-settings-group">
            <summary id="preview-directions-label" data-i18n="render.viewAndGuides"></summary>
            <div class="render-settings-group-body">
              <div class="render-presets-grid" data-preview-directions role="group" aria-labelledby="preview-directions-label"></div>
              <div class="render-camera-switches">
                <label class="toggle"><b data-i18n="shared.arrows"></b><input id="show-arrows" type="checkbox" role="switch"><span aria-hidden="true"></span></label>
                <label class="toggle"><b data-i18n="shared.invertH"></b><input id="invert-h" type="checkbox" role="switch"><span aria-hidden="true"></span></label>
                <label class="toggle"><b data-i18n="shared.invertV"></b><input id="invert-v" type="checkbox" role="switch"><span aria-hidden="true"></span></label>
              </div>
            </div>
          </details>
          <div class="render-presets">
            <strong id="render-presets-label" data-i18n="render.presets"></strong>
            <div class="render-presets-grid" data-render-presets role="group" aria-labelledby="render-presets-label"></div>
          </div>
          <label class="toggle render-texture-only"><b data-i18n="render.textureOnly"></b><input id="texture-only" type="checkbox" role="switch"><span aria-hidden="true"></span></label>
          <p class="render-settings-hint" id="render-raw-hint" data-render-raw-hint data-i18n="render.rawHint" hidden></p>
          <div data-render-fields></div>
          <p class="render-settings-hint" id="render-cloth-hint" data-render-cloth-hint data-i18n="render.clothHint" hidden></p>
          <p class="render-settings-hint" data-render-no-region data-i18n="render.noClothRegion" aria-live="polite" hidden></p>
          <details class="render-advanced">
            <summary data-i18n="render.advanced"></summary>
            <div data-render-advanced-fields></div>
          </details>
          <button class="theme" type="button" data-render-reset data-i18n="render.reset"></button>
          <p class="render-settings-hint" data-render-hint data-i18n="render.hint"></p>
        </div>
      </div>
      <details id="model-info" hidden>
        <summary class="model-info-header">
          <div id="detail-info-header"><span id="info-chevron" aria-hidden="true"></span><span id="model-icon" class="model-icon" data-i18n-attrs="title:shared.modelIcon" aria-hidden="true">❓</span><strong data-i18n="shared.modelInfo"></strong><span id="detail-summary"></span></div>
          <div id="detail-loading-header" hidden><span class="spinner" aria-hidden="true"></span><strong data-i18n="shared.switching"></strong><span id="detail-loading-stage"></span></div>
          <button id="copy-info" class="theme" data-i18n-attrs="title:shared.copyInfoTip" disabled></button>
        </summary>
        <dl id="details" data-i18n-attrs="aria-label:shared.modelInfo"></dl>
        <div id="details-loading" hidden><span class="spinner" aria-hidden="true"></span><span data-i18n="shared.detailsLoading"></span></div>
      </details>
      <div id="model-action-status" role="status"></div>
    </section>
  </main>
  <div id="icon-panel" class="icon-panel" hidden>
    <div class="icon-backdrop" data-icon-close></div>
    <div class="icon-dialog" role="dialog" aria-modal="true" aria-labelledby="icon-title">
      <div class="icon-head">
        <strong id="icon-title" data-i18n="shared.localIcons"></strong>
        <input id="icon-filter" type="search" data-i18n-attrs="placeholder:shared.iconFilter;aria-label:shared.iconFilter">
        <button id="icon-close" class="theme" type="button" data-i18n="shared.close"></button>
      </div>
      <div id="icon-loading" class="loading-content" hidden><strong data-loading-title></strong><span data-loading-stage aria-live="polite"></span><progress max="100"></progress></div>
      <p id="icon-status" class="icon-status" aria-live="polite"></p>
      <p id="icon-feedback" class="icon-feedback" hidden aria-live="polite"></p>
      <div id="icon-grid" class="icon-grid"></div>
      <nav id="icon-pagination" class="mesh-pagination icon-pagination" data-i18n-attrs="aria-label:shared.iconPagination" hidden></nav>
    </div>
  </div>`

const languageButton = document.querySelector<HTMLButtonElement>('#language')!
const languagePopup = document.querySelector<HTMLElement>('#language-popover')!
const localeButtons = [...languagePopup.querySelectorAll<HTMLButtonElement>('[data-locale]')]
function markLocale(id: string) {
  for (const button of localeButtons) button.setAttribute('aria-pressed', String(button.dataset.locale === id))
}
const texturePreview = createTexturePreview()
const renderSettings = bindRenderSettings(texturePreview.apply)
markLocale(initLocale())
applyLocale()
const refreshAbout = initAbout()

const choose = document.querySelector<HTMLButtonElement>('#choose')!
const restoreSteam = document.querySelector<HTMLButtonElement>('#restore-steam')!
const restoreNetease = document.querySelector<HTMLButtonElement>('#restore-netease')!
const clientBadge = document.querySelector<HTMLButtonElement>('#client-badge')!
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
const install = document.querySelector<HTMLElement>('#install')!
clientBadge.addEventListener('click', () => showClientInfoPopover(clientBadge))
const title = document.querySelector<HTMLElement>('#title')!
const meta = document.querySelector<HTMLElement>('#meta')!
const selectionInfo = document.querySelector<HTMLElement>('#selection-info')!
const selectionLoading = document.querySelector<HTMLElement>('#selection-loading')!
const selectionLoadingStage = document.querySelector<HTMLElement>('#selection-loading-stage')!
const modelInfo = document.querySelector<HTMLDetailsElement>('#model-info')!
const detailSummary = document.querySelector<HTMLElement>('#detail-summary')!
const actionStatus = document.querySelector<HTMLElement>('#model-action-status')!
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
const notification = document.querySelector<HTMLElement>('#notification')!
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
const directionArrows = new THREE.Group(); directionArrows.visible = false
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
let iconIndexError: unknown
let modelIconRequest = 0
let entries: MeshEntry[] = []; let shownEntries: MeshEntry[] = []; let materialResolver: MaterialResolver | undefined; let selectedEntry: MeshEntry | undefined; let renderedEntry: MeshEntry | undefined; let coloredEntry: MeshEntry | undefined; let current: THREE.Mesh | undefined; let currentData: MeshData | undefined; let currentTexture: THREE.Texture | undefined; let colorAbort: AbortController | undefined; let colorRequest = 0; let renderRequest = 0; let mode: ViewMode = window.innerWidth < 1100 ? 'triple-y' : 'triple-x'
type ComparisonPreview = { scene: THREE.Scene; mesh: THREE.Mesh; arrows: THREE.Group }
let comparisonScenes: ComparisonPreview[] = []
let proportions = proportionPresets.default
let fittedRadius = 0, fittedDistance = 0, fittedAspect = 0
let currentBacklightMask: BacklightMask | undefined
let pendingTextureFrame: { request: number; path: string; started: number; renderStarted: boolean } | undefined
const operationGate = new OperationGate()
let indexSource: 'choose' | 'restore' | 'startup' | undefined
let notificationTimer: number | undefined
let selectedFileInfo: FileInfo | undefined
let currentGeometryInfo: GeometryInfo | undefined
let currentMaterialInfo: MaterialInfo | undefined
let currentMaterialStatus = msg('shared.waitRender')
let detailSummaryText = msg('shared.selectedWaiting')
let textureOutcome: TextureOutcome = { kind: 'notRequested' }
let actionMessage: Message = ''
function setActionStatus(message: Message) { actionMessage = message; actionStatus.textContent = formatMessage(message) }
let modelTransitionStage: Message | undefined
type DetailKey = 'package' | 'directory' | 'format' | 'size' | 'modified' | 'relativePath' | 'browserPath' | 'version' | 'animated' | 'vertices' | 'faces' | 'uvs' | 'materialStatus' | 'materialSource' | 'shader' | 'texture' | 'texturePath'
const detailLabels: Record<DetailKey, string> = {
  package: 'web.package', directory: 'web.directory', format: 'web.format', size: 'web.size', modified: 'web.modified',
  relativePath: 'shared.relativePath', browserPath: 'web.browserPath', version: 'web.meshVersion', animated: 'web.animated',
  vertices: 'shared.vertices', faces: 'shared.faces', uvs: 'UV', materialStatus: 'web.materialStatus', materialSource: 'web.materialSource', shader: 'web.shader',
  texture: 'shared.color', texturePath: 'web.texturePath',
}
let detailValues = new Map<DetailKey, Message>()
const PAGE_SIZES = [10, 20, 50, 100, 200]
const storedPageSize = Number(localStorage.getItem('sky-model-viewer-page-size'))
let pageSize = PAGE_SIZES.includes(storedPageSize) ? storedPageSize : 100
let page = 1
pageSizeSelect.value = String(pageSize)
const indexLoading = bindLoadingView(document.querySelector('#index-loading')!)
const previewLoading = bindLoadingView(stageLoading)
const iconLoading = bindLoadingView(document.querySelector('#icon-loading')!)
const iconAction = document.querySelector<HTMLButtonElement>('#icons')!
let foreground: { token: OperationToken; view: typeof indexLoading; id: number; stage: LoadingProgress['stage'] } | undefined
const iconPanel = initIconPanel(
  () => assets && clientKind ? { assets, kind: clientKind } : undefined,
  async () => {
    const index = await meshIcons
    if (!index) throw iconIndexError ?? new Error(t('shared.noIconMapping'))
    return index.library
  },
  (entry) => openIconModel(entry),
)

function clientLabel(kind: ClientKind): string {
  return t(kind === 'netease' ? 'shared.netease' : 'shared.steam')
}

function activeRootName(): string {
  return (clientKind && savedRoots[clientKind]?.name) || t('shared.choose')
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
    clientBadge.textContent = `${kind === 'netease' ? '🏮' : '🌍'} ${clientLabel(kind)}`
    clientBadge.dataset.kind = kind
    return
  }
  const hasSaved = Boolean(savedRoots.steam || savedRoots.netease)
  clientBadge.textContent = hasSaved ? `⏳ ${t('shared.notLoaded')}` : `❔ ${t('shared.notSelected')}`
  clientBadge.dataset.kind = hasSaved ? 'idle' : 'none'
}

function updateSavedSummary() {
  if (clientKind) {
    install.textContent = t('shared.selected')
    return
  }
  const saved = [
    savedRoots.steam ? clientLabel('steam') : '',
    savedRoots.netease ? clientLabel('netease') : '',
  ].filter(Boolean)
  install.textContent = saved.length
    ? t('shared.remembered', { names: saved.join(' / ') })
    : t('shared.noClient')
}

function showClientInfoPopover(anchor: HTMLElement) {
  const name = activeRootName()
  const root = clientKind && savedRoots[clientKind] ? savedRoots[clientKind] : undefined
  const label = root ? `${clientLabel(clientKind!)} · ${name}` : t('shared.noClient')
  const rows = clientInfo ? [
    [t('shared.gameVersion'), clientInfo.version],
    [t('shared.build'), clientInfo.buildNumber],
    [t('shared.branch'), clientInfo.branch],
    [t('shared.channel'), clientInfo.channel],
    [t('shared.environment'), clientInfo.environment],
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
    <p>${escapeHtml(t('web.clientNote'))}</p>
    <button id="client-info-copy" type="button">${escapeHtml(t('web.copyFolder'))}</button>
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
    const client = clientLabel(kind)
    button.textContent = `↩️ ${t('shared.restore', { client })} ${kind === 'steam' ? '🌍' : '🏮'}`
    button.title = root ? t('shared.restore', { client: `${root.name} (${client})` }) : t('shared.noSaved', { client })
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
  const geometry = currentGeometryInfo
  const detail = textureSummary(usesTexture(mode) ? textureOutcome : { kind: 'notRequested' })
  detailSummary.textContent = formatMessage(geometry ? msg('shared.modelGeometrySummary', {
    vertices: geometry.vertices.toLocaleString(), faces: geometry.faces.toLocaleString(), uvs: geometry.uvCount.toLocaleString(), detail,
  }) : detailSummaryText)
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
    const label = document.createElement('dt'); label.textContent = t(detailLabels[key])
    const content = document.createElement('dd'); content.textContent = formatMessage(value); content.title = content.textContent
    item.append(label, content)
    nodes.push(item)
  }
  details.replaceChildren(...nodes)
}

function updateModelTransition(stage: Message) {
  modelTransitionStage = stage
  selectionLoadingStage.textContent = formatMessage(stage)
  detailLoadingStage.textContent = formatMessage(stage)
}

function beginModelTransition(stage: Message) {
  updateModelTransition(stage)
  selectionInfo.hidden = true
  selectionLoading.hidden = false
  renderDetails()
  updateBusyUi()
}

function endModelTransition() {
  modelTransitionStage = undefined
  selectionInfo.hidden = false
  selectionLoading.hidden = true
  renderDetails()
  updateBusyUi()
}

function setDetails(values: Partial<Record<DetailKey, Message>>, replace = false) {
  if (replace) detailValues = new Map()
  for (const [key, value] of Object.entries(values) as [DetailKey, Message | undefined][]) {
    if (value) detailValues.set(key, value)
    else detailValues.delete(key)
  }
  renderDetails()
}

function showSelectedDetails(entry: MeshEntry, inspectFile = true) {
  const parts = entry.path.split('/')
  const packageName = entry.handle.pakLocation?.pak ?? (parts[0] || msg('shared.unknown'))
  const directory = parts.slice(1, -1).join('/') || msg('web.rootDirectory')
  const category = meshCategory(entry.path)
  setMeta(category ? `${category} · ${entry.path}` : entry.path)
  textureOutcome = { kind: 'notRequested' }
  selectedFileInfo = undefined; currentGeometryInfo = undefined; currentMaterialInfo = undefined; currentMaterialStatus = msg('shared.waitRender'); detailSummaryText = msg('shared.selectedWaiting')
  setDetails({
    package: packageName, directory, format: '.mesh', relativePath: entry.path, materialStatus: currentMaterialStatus,
    browserPath: assetDisplayPath(activeRootName(), clientKind!, entry.path, entry.handle.pakLocation),
  }, true)
  if (!inspectFile) return
  void entry.handle.getFile().then((file) => {
    if (selectedEntry !== entry) return
    selectedFileInfo = describeFile(file)
    setDetails({ size: formatBytes(file.size), modified: new Date(file.lastModified).toLocaleString('zh-CN') })
  }).catch(() => undefined)
}

function showMeshDetails(diagnostics: ReturnType<typeof meshDiagnostics>) {
  currentGeometryInfo = diagnostics
  setDetails({
    version: diagnostics.version, animated: msg(diagnostics.animated ? 'web.hasAnimation' : 'web.noAnimation'),
    vertices: diagnostics.vertices.toLocaleString(), faces: diagnostics.faces.toLocaleString(), uvs: diagnostics.uvCount.toLocaleString(),
  })
}

function showMaterialDetails(resolved: ResolvedTexture) {
  currentMaterialStatus = msg('shared.textureLoaded')
  currentMaterialInfo = {
    status: formatMessage(currentMaterialStatus), source: resolved.source, materialName: resolved.materialName, shader: resolved.shader,
    diffuseTexture: resolved.diffuseTex, imageSource: resolved.imageSource, textureRelativePath: resolved.relativePath, texturePakLocation: resolved.pakLocation,
    textureFile: describeFile(resolved.file),
  }
  setDetails({
    materialStatus: currentMaterialStatus, materialSource: resolved.source, shader: resolved.shader || msg('web.undeclared'), texture: resolved.diffuseTex,
    texturePath: assetDisplayPath(activeRootName(), clientKind!, resolved.relativePath, resolved.pakLocation),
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

function updateCopyInfoButton() {
  copyInfoButton.replaceChildren(createIcon(Copy, { width: 15, height: 15, 'aria-hidden': 'true' }), t('shared.copyInfo'))
}

async function writeClipboard(value: string) {
  if (navigator.clipboard?.writeText) { await navigator.clipboard.writeText(value); return }
  const textarea = document.createElement('textarea'); textarea.value = value; textarea.style.position = 'fixed'; textarea.style.opacity = '0'; document.body.append(textarea); textarea.select()
  try { if (!document.execCommand('copy')) throw new Error(t('shared.clipboardDenied')) } finally { textarea.remove() }
}

infoChevron.append(createIcon(ChevronRight, { width: 15, height: 15 }))
copyInfoButton.addEventListener('click', async (event) => {
  event.preventDefault()
  event.stopPropagation()
  const entry = selectedEntry
  if (!entry || !clientKind) return
  try {
    const materialStatus = formatMessage(currentMaterialStatus)
    const json = JSON.stringify(buildModelInfo({
      rootName: activeRootName(), clientKind, entryPath: entry.path, entryPakLocation: entry.handle.pakLocation, file: selectedFileInfo,
      geometry: currentGeometryInfo, material: currentMaterialInfo && { ...currentMaterialInfo, status: materialStatus },
      materialStatus, renderer: rendererInfo(),
    }), null, 2)
    await writeClipboard(json)
    if (selectedEntry === entry) setActionStatus(msg('shared.modelInfoCopied'))
    log.info('model', 'info_copied', 'Model information JSON copied', { path: entry.path })
  } catch (error) {
    if (selectedEntry === entry) {
      setActionStatus('')
      showNotification(msg('shared.copyModelInfoFailed', { error: errorText(error) }), 'error', true)
    }
    log.error('model', 'copy_failed', 'Model information copy failed', { path: entry.path }, error)
  }
})
updateCopyInfoButton()
type ThemeMode = 'system' | 'light' | 'dark'
let themeMode = (localStorage.getItem('sky-model-viewer-theme') as ThemeMode | null) ?? 'system'
const systemTheme = matchMedia('(prefers-color-scheme: dark)')
function applyTheme() { const dark = themeMode === 'dark' || (themeMode === 'system' && systemTheme.matches); const background = new THREE.Color(dark ? 0x202124 : 0xf7f8fa); document.documentElement.dataset.theme = dark ? 'dark' : 'light'; themeButton.textContent = themeMode === 'system' ? `🖥️ ${t('shared.systemTheme')}` : themeMode === 'light' ? `☀️ ${t('shared.lightTheme')}` : `🌙 ${t('shared.darkTheme')}`; scene.background = background; comparisonScenes.forEach((item) => { item.scene.background = background }) }
themeButton.addEventListener('click', () => { themeMode = themeMode === 'system' ? 'light' : themeMode === 'light' ? 'dark' : 'system'; localStorage.setItem('sky-model-viewer-theme', themeMode); applyTheme() })
systemTheme.addEventListener('change', () => { if (themeMode === 'system') applyTheme() }); applyTheme()
type FontMode = 'design' | 'system'
let fontMode = (localStorage.getItem('sky-model-viewer-font') as FontMode | null) ?? 'design'
function applyFont() { document.documentElement.dataset.font = fontMode; fontButton.textContent = `🔤 ${t(fontMode === 'design' ? 'shared.designFont' : 'shared.systemFont')}` }
fontButton.addEventListener('click', () => { fontMode = fontMode === 'design' ? 'system' : 'design'; localStorage.setItem('sky-model-viewer-font', fontMode); applyFont() })
applyFont()
showArrows.checked = true
showArrows.addEventListener('change', syncArrowVisibility)
invertHorizontal.checked = invertVertical.checked = false
const previewView = bindPreviewView(document.querySelector<HTMLElement>('#render-settings')!, setProportions,
  (direction) => framePreview(previewViewDirection(direction)))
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
  modelNotice = false
  notification.classList.remove('is-visible')
  const version = ++notificationVersion
  window.setTimeout(() => { if (version === notificationVersion) notification.hidden = true }, 180)
}

let notificationVersion = 0
let modelNotice = false
function hideModelNotice() { if (modelNotice) hideNotification() }
let refreshNotification: (() => void) | undefined
function showNotification(message: Message, severity: NotificationSeverity, withTitle = false) {
  if (notificationTimer !== undefined) window.clearTimeout(notificationTimer)
  notificationTimer = undefined
  notificationVersion++
  modelNotice = withTitle
  notification.className = `notification ${severity}`
  notification.replaceChildren()
  notification.setAttribute('role', severity === 'error' ? 'alert' : 'status')
  if (severity === 'progress') notification.append(createSpinner())
  else notification.append(createIcon(severity === 'success' ? Check : withTitle && severity === 'warning' ? TriangleAlert : X, { width: 16, height: 16, 'aria-hidden': 'true' }))
  const text = document.createElement('span')
  const title = document.createElement('strong')
  const body = document.createElement('span')
  if (withTitle && severity !== 'progress') text.append(title)
  text.append(body)
  refreshNotification = () => { title.textContent = t('native.' + severity); body.textContent = formatMessage(message) }
  refreshNotification(); notification.append(text)
  if (severity === 'warning' || severity === 'error') {
    const close = document.createElement('button'); close.type = 'button'; close.className = 'notification-close'; close.dataset.i18nAttrs = 'aria-label:shared.close'; close.setAttribute('aria-label', t('shared.close'))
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
  if (busy) button.append(createSpinner(), label.replace(/^(?:📁|🔍) /, ''))
  else button.append(label)
}

function updateRenderButton(loading: boolean) {
  const label = document.createElement('span'); label.textContent = t(loading ? 'shared.rendering' : 'shared.render')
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
  iconAction.disabled = assets === undefined
  onlyIcons.disabled = busy || !meshIconPaths?.size
  pageSizeSelect.disabled = busy
  updateRestoreButtons()
  filter.disabled = busy || entries.length === 0
  list.toggleAttribute('inert', busy)
  list.setAttribute('aria-busy', String(busy))
  renderButton.disabled = busy || !selectedEntry
  clearButton.disabled = busy || !selectedEntry
  for (const button of modeButtons) button.disabled = loadingModel || loadingColor
  updateHeaderAction(choose, indexing && indexSource === 'choose', `📁 ${t('shared.choose')}`)
  updateHeaderAction(indexButton, indexing && indexSource !== 'choose', `🔍 ${t('shared.index')}`)
  updateRenderButton(loadingModel)
  if (indexing) install.textContent = `⏳ ${t('shared.loading')}`
  else if (clientKind) install.textContent = t('shared.selected')
}

function beginOperation(kind: OperationKind, initial: LoadingProgress, source?: 'choose' | 'restore' | 'startup') {
  const token = operationGate.begin(kind)
  indexSource = kind === 'index' ? source : undefined
  const view = kind === 'index' ? indexLoading : previewLoading
  const title = kind === 'index' ? 'shared.indexing' : kind === 'render' ? 'shared.switching' : 'shared.readingTexture'
  if (kind !== 'index') stageLoading.classList.toggle('nonblocking', kind === 'color')
  foreground = { token, view, id: view.begin(title, initial), stage: initial.stage }
  updateBusyUi()
  return token
}

function reportOperation(token: OperationToken, progress: LoadingProgress) {
  if (foreground?.token !== token || !operationGate.isCurrent(token)) return
  foreground.view.report(foreground.id, progress)
  if (foreground.stage !== progress.stage && token.kind === 'render') updateModelTransition(msg('shared.stage' + progress.stage))
  foreground.stage = progress.stage
}

function endOperation(token: OperationToken) {
  if (!operationGate.finish(token)) return false
  if (foreground?.token === token) {
    foreground.view.end(foreground.id)
    foreground = undefined
  }
  indexSource = undefined
  updateBusyUi()
  return true
}

function completeOperation(token: OperationToken, message: Message, severity: Exclude<NotificationSeverity, 'progress'>, withTitle = false) {
  if (endOperation(token)) showNotification(message, severity, withTitle)
}

updateBusyUi()
const clearLabel = document.createElement('span'); clearLabel.dataset.i18n = 'shared.clear'; clearLabel.textContent = t('shared.clear')
clearButton.append(createIcon(Eraser, { width: 16, height: 16, 'aria-hidden': 'true' }), clearLabel)
function comparisonLayout() { return mode === 'triple-x' || mode === 'triple-y' ? mode : undefined }

function fitCameraToViewport(aspect: number) {
  if (!fittedRadius || (fittedDistance && aspect === fittedAspect)) return
  const distance = previewFitDistance(fittedRadius, camera.fov, aspect)
  // Layout changes keep the current pan, orbit and relative zoom. Only a view button resets them.
  if (fittedDistance) camera.position.sub(controls.target).multiplyScalar(distance / fittedDistance).add(controls.target)
  fittedDistance = distance
  fittedAspect = aspect
  camera.near = Math.max(0.0001, fittedRadius * 0.001)
  camera.far = Math.max(100, distance * 20)
  camera.updateProjectionMatrix()
}

function framePreview(direction: THREE.Vector3) {
  const sphere = current?.geometry.boundingSphere
  if (!sphere) return
  // Apply and flush any pending pan/orbit inertia before replacing the camera pose.
  const damping = controls.enableDamping
  controls.enableDamping = false
  controls.update()
  fittedRadius = previewFitRadius(sphere.radius, proportions)
  fittedDistance = 0
  fitCameraToViewport(previewFitAspect(stage.clientWidth, stage.clientHeight, comparisonLayout()))
  controls.target.copy(sphere.center)
  camera.position.copy(sphere.center).addScaledVector(direction, fittedDistance)
  controls.update()
  controls.enableDamping = damping
}

function frame() {
  const width = stage.clientWidth
  const height = stage.clientHeight
  if (width === 0 || height === 0) {
    requestAnimationFrame(frame)
    return
  }
  if (width !== renderSize.x || height !== renderSize.y) {
    // Resizing clears the drawing buffer. Do it here so the same frame repaints it.
    renderer.setSize(width, height, false)
    renderSize.set(width, height)
    camera.aspect = width / height
    camera.updateProjectionMatrix()
  }
  const layout = comparisonLayout()
  fitCameraToViewport(previewFitAspect(width, height, layout))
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
  if (layout) {
    const originalAspect = camera.aspect
    renderer.setScissorTest(true)
    const viewports = comparisonViewports(width, height, layout)
    comparisonScenes.forEach((item, index) => {
      const viewport = viewports[index]!
      if (!viewport.width || !viewport.height) return
      camera.aspect = viewport.width / viewport.height
      camera.updateProjectionMatrix()
      renderer.setViewport(viewport.x, viewport.y, viewport.width, viewport.height)
      renderer.setScissor(viewport.x, viewport.y, viewport.width, viewport.height)
      renderer.render(item.scene, camera)
    })
    camera.aspect = originalAspect
    camera.updateProjectionMatrix()
    renderer.setScissorTest(false)
  }

  renderer.setViewport(0, 0, width, height)
  renderer.setScissor(0, 0, width, height)
  if (!layout) renderer.render(scene, camera)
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
requestAnimationFrame(frame)

type ResourceEntry = { path: string; handle: FileHandleLike }
async function* walk(directory: DirectoryHandleLike, prefix = ''): AsyncGenerator<ResourceEntry> {
  for await (const [name, handle] of directory.entries()) {
    const path = prefix ? prefix + '/' + name : name
    if (handle.kind === 'directory') yield* walk(handle, path)
    else yield { path, handle }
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
async function indexRoot(root: FileSystemDirectoryHandle, source: 'choose' | 'restore' | 'startup', expectedKind?: ClientKind) {
  if (operationGate.current) return
  const started = performance.now()
  const operation = beginOperation('index', { stage: 'DetectClient' }, source)
  const report = (progress: LoadingProgress) => reportOperation(operation, progress)
  let disposePending: (() => void) | undefined
  try {
    await yieldToPaint()
    await root.getFileHandle('Sky.exe')
    const kind = await detectClient(root)
    if (expectedKind && kind !== expectedKind) {
      completeOperation(operation, msg('shared.clientMismatch', { client: clientLabel(kind) }), 'error')
      return
    }
    let assetsDir: DirectoryHandleLike
    if (kind === 'netease') {
      const created = await createNeteaseAssets(root, report)
      assetsDir = created.assets
      disposePending = created.dispose
    } else {
      report({ stage: 'ScanFiles', done: 0 })
      const data = await root.getDirectoryHandle('data')
      assetsDir = asDirectory(await data.getDirectoryHandle('assets'))
    }
    const scanned: ResourceEntry[] = []
    const pause = loadingChunk()
    for await (const file of walk(assetsDir)) {
      scanned.push(file)
      if (kind === 'steam') report({ stage: 'ScanFiles', done: scanned.length })
      const wait = pause()
      if (wait) await wait
    }
    const nextEntries: MeshEntry[] = [], nextObjects: ObjectEntry[] = []
    const total = scanned.length
    report({ stage: 'IndexModels', done: 0, total })
    for (const [index, entry] of scanned.entries()) {
      const name = entry.handle.name.toLowerCase()
      if (name.endsWith('.mesh') && entry.path.includes('Data')) nextEntries.push(entry)
      else if (name === 'objects.level.bin') nextObjects.push(entry)
      report({ stage: 'IndexModels', done: index + 1, total })
      const wait = pause()
      if (wait) await wait
    }
    report({ stage: 'UpdateList' })
    await yieldToPaint()
    nextEntries.sort((a, b) => a.path.localeCompare(b.path))
    nextObjects.sort((a, b) => a.path.localeCompare(b.path))
    const nextClientInfo = await loadClientInfo(root).catch(() => undefined)
    const nextResolver = new MaterialResolver(assetsDir, nextObjects, kind)

    // The old client stays usable until the next index is ready to install.
    iconPanel?.invalidate()
    clearSelection(true)
    materialResolver?.dispose()
    neteaseDispose?.()
    neteaseDispose = disposePending
    disposePending = undefined
    assets = assetsDir
    clientKind = kind
    clientInfo = nextClientInfo
    entries = nextEntries
    materialResolver = nextResolver
    savedRoots[kind] = root
    meshIconPaths = undefined
    onlyIcons.disabled = true
    resetMeshIconCache()
    meshIcons = buildMeshIconSet(assetsDir, kind, nextEntries)
    updateRestoreButtons()
    updateSavedSummary()
    updateClientBadge(kind)
    filter.value = ''
    page = 1
    renderList()
    log.info('assets', 'index_complete', 'Sky assets indexed', { root: root.name, kind, meshes: entries.length, objectFiles: nextObjects.length, milliseconds: performance.now() - started })
    completeOperation(operation, msg('shared.indexed', { count: entries.length.toLocaleString() }), 'success')
    if (source === 'choose') await saveRoot(kind, root).catch(() => undefined)
    await saveLastClient(kind).catch(() => undefined)
  } catch (error) {
    if (!(error instanceof DOMException && error.name === 'AbortError')) {
      const message = msg('shared.indexFailed', { error: error instanceof Error ? error.message : String(error) })
      log.error('assets', 'index_failed', 'Sky asset indexing failed', { root: root.name }, error)
      completeOperation(operation, message, 'error')
    }
  } finally {
    disposePending?.()
    endOperation(operation)
  }
}

choose.addEventListener('click', async () => {
  if (operationGate.current) return
  try { await indexRoot(await window.showDirectoryPicker({ mode: 'read' }), 'choose') }
  catch (error) {
    if (!(error instanceof DOMException && error.name === 'AbortError')) showNotification(msg('shared.invalidDirectory'), 'error')
  }
})
indexButton.addEventListener('click', async () => {
  if (operationGate.current) return
  if (!clientKind || !savedRoots[clientKind]) {
    showNotification(msg('shared.noClient'), 'warning')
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
    showNotification(msg('shared.noSaved', { client: label }), 'warning')
    return
  }
  try {
    const permission = await root.queryPermission({ mode: 'read' })
    if (permission !== 'granted' && (!requestAccess || await root.requestPermission({ mode: 'read' }) !== 'granted')) {
      showNotification(msg('web.permissionNeeded', { client: clientLabel(kind) }), 'warning')
      return
    }
    await indexRoot(root, requestAccess ? 'restore' : 'startup', kind)
  } catch {
    showNotification(msg('web.folderUnavailable', { client: clientLabel(kind) }), 'error')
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
    showNotification(msg('shared.iconMissingModel', { name: entry.name }), 'error')
    return
  }
  const button = [...list.querySelectorAll<HTMLButtonElement>('.mesh')]
    .find((item) => item.dataset.path === mesh.path)
  const alreadySelected = selectedEntry === mesh
  select(mesh, button)
  if (!autoRender.checked || alreadySelected) void load(mesh)
}

function renderMeshPagination(totalPages: number) {
  const changePage = (next: number) => {
    page = next
    renderList()
    list.scrollTop = 0
  }
  for (const target of [paginationTop, paginationBottom]) {
    renderPagination(target, page, totalPages, changePage)
  }
}

let matchingCount = 0
function updateListLabels() {
  const pages = Math.max(1, Math.ceil(matchingCount / pageSize))
  count.textContent = assets ? t(onlyIcons.checked && meshIconPaths?.size ? 'shared.iconPage' : 'shared.page', { page, pages, count: matchingCount.toLocaleString() }) : t('shared.noIndex')
  renderMeshPagination(matchingCount === 0 ? 0 : pages)
}

function renderList() {
  const query = filter.value.trim().toLowerCase()
  const base = query ? entries.filter((entry) => entry.path.toLowerCase().includes(query)) : entries
  const iconPaths = meshIconPaths
  const matches = onlyIcons.checked && iconPaths?.size ? base.filter((entry) => iconPaths.has(entry.path)) : base
  const totalPages = Math.max(1, Math.ceil(matches.length / pageSize))
  page = Math.min(Math.max(1, page), totalPages)
  const start = (page - 1) * pageSize
  shownEntries = matches.slice(start, start + pageSize)
  matchingCount = matches.length
  updateListLabels()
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

async function buildMeshIconSet(assetsDir: DirectoryHandleLike, kind: ClientKind, models: MeshEntry[]) {
  iconAction.setAttribute('aria-busy', 'true')
  iconIndexError = undefined
  const id = iconLoading.begin('shared.iconsLoading', { stage: 'ReadOutfits' })
  const report = (progress: LoadingProgress) => iconLoading.report(id, progress)
  try {
    const index = await getMeshIconIndex({ assets: assetsDir, kind }, report)
    if (assets !== assetsDir) return null
    const paths = new Set<string>()
    const pause = loadingChunk()
    const total = models.length
    report({ stage: 'MatchIcons', done: 0, total })
    for (const [offset, entry] of models.entries()) {
      if (assets !== assetsDir) return null
      const outfit = index.lookup(entry.handle.name)
      if (outfit && index.library.supports(outfit.icon)) paths.add(entry.path)
      report({ stage: 'MatchIcons', done: offset + 1, total })
      const wait = pause()
      if (wait) await wait
    }
    if (assets !== assetsDir) return null
    meshIconPaths = paths
    updateBusyUi()
    if (onlyIcons.checked) renderList()
    return index
  } catch (error) {
    if (assets === assetsDir) {
      iconIndexError = error
      onlyIcons.disabled = true
      if (onlyIcons.checked) renderList()
      log.warn('icons', 'index_failed', 'Icon index failed', { kind }, error)
    }
    return null
  } finally {
    iconLoading.end(id)
    if (assets === assetsDir) iconAction.removeAttribute('aria-busy')
  }
}
function select(entry: MeshEntry, selected?: HTMLButtonElement) {
  if (operationGate.current) return
  const changed = selectedEntry !== entry
  document.querySelector('.mesh.selected')?.classList.remove('selected')
  selected?.classList.add('selected')
  selectedEntry = entry
  title.textContent = entry.path.split('/').at(-1)!.replace(/\.mesh$/i, '')
  if (changed) {
    setActionStatus('')
    hideModelNotice()
    showSelectedDetails(entry, !autoRender.checked)
  }
  updateBusyUi()
  void updateModelIcon(entry)
  if (changed && autoRender.checked) renderSelection()
}
function renderSelection() { if (selectedEntry && !operationGate.current) void load(selectedEntry) }
renderButton.addEventListener('click', renderSelection)
clearButton.addEventListener('click', () => clearSelection(false, true))
document.addEventListener('keydown', (event) => {
  const target = event.target as HTMLElement | null
  if (target?.closest('#render-settings, input, textarea, select, [contenteditable="true"]')) return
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
  const operation = beginOperation('render', { stage: 'ReadMesh' })
  hideModelNotice()
  setActionStatus('')
  showSelectedDetails(entry, false)
  beginModelTransition(msg('shared.stageReadMesh'))
  log.info('mesh', 'load_begin', 'Starting model load', { request, path: entry.path })
  try {
    await yieldToPaint()
    const file = await entry.handle.getFile()
    log.debug('mesh', 'file_read_begin', 'Reading model file', { request, path: entry.path, bytes: file.size })
    if (request !== renderRequest) return
    selectedFileInfo = describeFile(file)
    const buffer = await file.arrayBuffer()
    reportOperation(operation, { stage: 'ParseMesh' })
    const mesh = await parseMeshInWorker(buffer)
    log.debug('mesh', 'file_parse_complete', 'Model file parsed', { request, path: entry.path, milliseconds: performance.now() - started })
    if (request !== renderRequest) return
    reportOperation(operation, { stage: 'PreparePreview' })
    show(mesh, entry)
    const diagnostics = meshDiagnostics(mesh)
    showMeshDetails(diagnostics)
    setDetails({ size: formatBytes(file.size), modified: new Date(file.lastModified).toLocaleString('zh-CN') })
    log.info('mesh', 'parse_complete', 'Mesh parsed', { path: entry.path, bytes: file.size, milliseconds: performance.now() - started, ...diagnostics })
    empty.hidden = true
    if (!usesTexture(mode)) { currentMaterialStatus = msg('shared.textureNotRequested'); setDetails({ materialStatus: currentMaterialStatus }) }
    const outcome = usesTexture(mode) ? await applyColor(entry, operation) : textureOutcome
    if (request !== renderRequest) return
    endModelTransition()
    completeModelOperation(operation, entry, outcome)
  } catch (error) {
    if (request !== renderRequest || error instanceof DOMException && error.name === 'AbortError') return
    const message = errorText(error)
    const failure = msg('shared.loadFailed', { error: message })
    clearRenderedScene()
    empty.hidden = false
    detailSummaryText = failure
    currentMaterialStatus = failure
    setDetails({ materialStatus: failure })
    log.error('mesh', 'render_failed', 'Mesh rendering failed', { path: entry.path }, error)
    completeOperation(operation, failure, 'error', true)
  } finally {
    if (request === renderRequest && modelTransitionStage) endModelTransition()
    endOperation(operation)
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
  currentBacklightMask?.texture.dispose(); currentBacklightMask = undefined
  current = undefined
  currentData = undefined
  currentTexture = undefined
  renderedEntry = undefined
  coloredEntry = undefined
  fittedRadius = fittedDistance = 0
  syncArrowVisibility()
  previewView.setHasModel(false)
  renderSettings.setApplicable(false)
}

function show(data: MeshData, entry: MeshEntry) {
  colorAbort?.abort(); colorAbort = undefined; colorRequest++; clearRenderedScene(); currentData = data; renderedEntry = entry
  const geometry = new THREE.BufferGeometry(); geometry.setAttribute('position', new THREE.BufferAttribute(data.positions, 3)); geometry.setAttribute('uv', new THREE.BufferAttribute(data.uvs, 2)); geometry.setIndex(new THREE.BufferAttribute(data.indices, 1)); geometry.computeVertexNormals(); geometry.computeBoundingSphere()
  geometry.computeBoundingBox(); texturePreview.setBounds(geometry.boundingBox!, geometry.boundingSphere!.radius)
  current = new THREE.Mesh(geometry, materialForMode()); scene.add(current)
  directionArrows.scale.setScalar(Math.max(geometry.boundingSphere!.radius * 0.4, 0.01))
  setProportions(proportions)
  framePreview(new THREE.Vector3(1, 1, 1).normalize())
  updateComparisonScenes()
  previewView.setHasModel(true)
}
function materialForMode(style: 'white' | 'color' | 'wire' = mode === 'triple-x' || mode === 'triple-y' ? 'white' : mode) {
  if (style === 'color' && currentTexture) return texturePreview.material(currentTexture, currentBacklightMask)
  return new THREE.MeshStandardMaterial({ color: style === 'white' ? 0xe6e9ef : 0xffffff, roughness: 0.72, metalness: 0.03, wireframe: style === 'wire', side: THREE.DoubleSide })
}
function syncArrowVisibility() {
  const visible = showArrows.checked && current !== undefined
  directionArrows.visible = visible
  for (const { arrows } of comparisonScenes) arrows.visible = visible
}

function setProportions(value: PreviewProportions) {
  proportions = value
  texturePreview.setProportions(value.width, value.depth)
  if (!current) return
  const center = current.geometry.boundingSphere!.center
  applyMeshProportions(current, center, value)
  for (const { mesh } of comparisonScenes) applyMeshProportions(mesh, center, value)
}

function disposeComparisonScenes() {
  for (const { mesh } of comparisonScenes) (mesh.material as THREE.Material).dispose()
  comparisonScenes = []
}
function updateComparisonScenes() {
  disposeComparisonScenes()
  if (!current) return
  for (const style of ['white', 'color', 'wire'] as const) {
    const item = new THREE.Scene()
    item.background = scene.background
    const lamp = new THREE.DirectionalLight(0xffffff, 2.2)
    lamp.position.set(3, 5, 4)
    const mesh = new THREE.Mesh(current.geometry, materialForMode(style))
    mesh.position.copy(current.position)
    mesh.scale.copy(current.scale)
    const arrows = directionArrows.clone()
    item.add(new THREE.HemisphereLight(0xffffff, 0x6e7b8e, 2.4), lamp, mesh, arrows)
    comparisonScenes.push({ scene: item, mesh, arrows })
  }
  syncArrowVisibility()
}
function updateMaterial() {
  renderSettings.setApplicable(Boolean(currentTexture && mode !== 'white' && mode !== 'wire'), Boolean(currentBacklightMask))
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
  const hadTexture = usesTexture(mode)
  mode = nextMode
  document.querySelector('.modes .active')?.classList.remove('active')
  document.querySelector<HTMLButtonElement>(`[data-mode="${mode}"]`)?.classList.add('active')
  stage.dataset.layout = mode; updateMaterial(); renderDetails()
  if (usesTexture(mode) && renderedEntry && renderedEntry === selectedEntry && !hadTexture) {
    if (textureOutcome.kind === 'ready' || textureOutcome.kind === 'fallback') {
      const feedback = modelLoadFeedback(title.textContent!, textureOutcome)
      if (feedback) showNotification(feedback.message, feedback.severity, true)
    } else void applyColor(renderedEntry)
  } else if (!usesTexture(mode)) {
    if (modelNotice && notification.classList.contains('warning')) hideNotification()
    colorAbort?.abort(); colorAbort = undefined
  }
}
modeButtons.forEach((button) => button.addEventListener('click', () => setMode(button.dataset.mode as ViewMode)))

function usesTexture(view: ViewMode) { return view !== 'white' && view !== 'wire' }

function completeModelOperation(operation: OperationToken, entry: MeshEntry, outcome: TextureOutcome) {
  const name = entry.path.split('/').at(-1)!.replace(/\.mesh$/i, '')
  const feedback = modelLoadFeedback(name, outcome)
  if (feedback) completeOperation(operation, feedback.message, feedback.severity, true)
}

async function applyColor(entry: MeshEntry, parentOperation?: OperationToken): Promise<TextureOutcome> {
  const resolver = materialResolver
  if (!current || !currentData || !resolver || renderedEntry !== entry || selectedEntry !== entry) return { kind: 'cancelled' }
  if (coloredEntry === entry && textureOutcome.kind === 'ready') return textureOutcome
  const operation = parentOperation ?? beginOperation('color', { stage: 'FindMaterial' })
  const ownsOperation = parentOperation === undefined
  if (ownsOperation) hideModelNotice()
  colorAbort?.abort()
  const abort = new AbortController(); colorAbort = abort
  const request = ++colorRequest
  const outdated = () => request !== colorRequest || renderedEntry !== entry || selectedEntry !== entry || !operationGate.isCurrent(operation)
  textureOutcome = { kind: 'reading' }
  currentMaterialStatus = msg('shared.readingTexture')
  setDetails({ materialStatus: currentMaterialStatus })
  let decoding = false
  log.info('material', 'color_begin', 'Starting color material load', { request, path: entry.path })
  try {
    reportOperation(operation, { stage: 'FindMaterial' })
    const resolved = await resolver.resolveTexture(entry, {
      signal: abort.signal,
      onProgress: ({ current, total }) => reportOperation(operation, { stage: 'ScanMaterial', done: current, total }),
      onReadTexture: () => reportOperation(operation, { stage: 'ReadTexture' }),
    })
    if (outdated() || abort.signal.aborted) return { kind: 'cancelled' }
    const { texture, description } = await textureWithDescription(resolved.file, progress => {
      if (progress.stage === 'ProcessTexture') decoding = true
      reportOperation(operation, progress)
    }, abort.signal, resolved.defaultFlip)
    const mask = await loadBacklightMask(resolver, entry, resolved, abort.signal)
    if (outdated() || abort.signal.aborted) { mask?.texture.dispose(); texture.dispose(); return { kind: 'cancelled' } }
    reportOperation(operation, { stage: 'PreparePreview' })
    currentTexture?.dispose(); currentTexture = texture; coloredEntry = entry
    currentBacklightMask?.texture.dispose(); currentBacklightMask = mask
    pendingTextureFrame = { request, path: entry.path, started: performance.now(), renderStarted: false }
    updateMaterial()
    textureOutcome = { kind: 'ready', ...description }
    showMaterialDetails(resolved)
    log.info('material', 'color_complete', 'Color material is ready for first-frame upload', { request, path: entry.path, texturePath: resolved.relativePath })
    if (ownsOperation) completeModelOperation(operation, entry, textureOutcome)
    return textureOutcome
  } catch (error) {
    if (outdated() || abort.signal.aborted || error instanceof DOMException && error.name === 'AbortError') return { kind: 'cancelled' }
    const failure = error instanceof TextureLoadError ? error : new TextureLoadError(decoding ? 'textureDecodeFailed' : 'textureReadFailed', errorText(error))
    const reason = msg('shared.' + failure.key, { error: failure.detail })
    textureOutcome = { kind: 'fallback', reason }
    currentMaterialStatus = msg('shared.textureFallbackReason', { reason })
    currentMaterialInfo = undefined
    updateMaterial()
    setDetails({ materialStatus: currentMaterialStatus, materialSource: undefined, shader: undefined, texture: undefined, texturePath: undefined })
    log.error('texture', 'color_failed', 'Color texture loading failed', { path: entry.path, reason: failure.key }, error)
    if (ownsOperation) completeModelOperation(operation, entry, textureOutcome)
    return textureOutcome
  } finally {
    if (!outdated() && textureOutcome.kind === 'reading') {
      textureOutcome = { kind: 'notRequested' }
      currentMaterialStatus = textureSummary(textureOutcome)
      setDetails({ materialStatus: currentMaterialStatus })
    }
    if (colorAbort === abort) colorAbort = undefined
    if (ownsOperation) endOperation(operation)
  }
}

function clearSelection(force = false, announce = false) {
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
  currentMaterialStatus = msg('shared.waitRender')
  detailSummaryText = msg('shared.selectedWaiting')
  selectedEntry = undefined
  modelIconRequest += 1
  modelIcon.textContent = '❓'
  document.querySelector('.mesh.selected')?.classList.remove('selected')
  title.textContent = t('shared.noModel')
  setMeta('')
  detailValues.clear()
  renderDetails()
  empty.hidden = false
  copyInfoButton.disabled = true
  textureOutcome = { kind: 'notRequested' }
  hideModelNotice()
  setActionStatus(announce ? msg('shared.previewCleared') : '')
  updateBusyUi()
}

let metaMessage: Message = ''
function setMeta(message: Message) { metaMessage = message; meta.textContent = formatMessage(message) }

function refreshLanguage() {
  applyLocale()
  updateClientBadge(clientKind)
  updateSavedSummary()
  updateBusyUi()
  updateListLabels()
  applyTheme()
  applyFont()
  updateCopyInfoButton()
  if (!selectedEntry) title.textContent = t('shared.noModel')
  setMeta(metaMessage)
  setActionStatus(actionMessage)
  foreground?.view.refresh()
  iconLoading.refresh()
  if (modelTransitionStage) updateModelTransition(modelTransitionStage)
  renderDetails()
  refreshNotification?.()
  refreshAbout()
  iconPanel?.refreshLocale()
}
languagePopup.addEventListener('beforetoggle', (event) => {
  if (event.newState !== 'open') return
  const anchor = languageButton.getBoundingClientRect()
  languagePopup.style.top = `${anchor.bottom + 6}px`
  languagePopup.style.left = `${Math.max(8, anchor.left)}px`
})
for (const button of localeButtons) button.addEventListener('click', () => {
  const id = button.dataset.locale!
  saveLocale(id)
  markLocale(id)
  languagePopup.hidePopover()
  languageButton.focus()
  refreshLanguage()
})
refreshLanguage()

window.addEventListener('pagehide', () => {
  materialResolver?.dispose()
}, { once: true })
