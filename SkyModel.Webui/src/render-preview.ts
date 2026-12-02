import { ShaderMaterial, DoubleSide, Vector2, Vector3, Vector4, type Box3, type Texture } from 'three'
import { normalizeRenderSettings, type RenderSettings } from './render-settings'
import catalog from './render-lighting.json'
import clothShader from './cloth-preview.glsl?raw'
import type { BacklightMask } from './cloth-regions'

export function createTexturePreview() {
  // All textured viewports use the same mutable uniforms, even when their materials are re-created.
  const lighting = { value: new Vector4() }
  const lightTints = { value: new Vector2() }
  const keyDirection = { value: new Vector3() }
  const textureOnly = { value: false }
  const clothAmount = { value: -1 } // 0 is experimental light A, not classic lighting.
  const transmission = { value: 0 }
  const clothField = { value: new Vector4(0, 0, 0, 1) }
  const inverseScale = { value: new Vector3(1, 1, 1) }
  const sceneAmbient = { value: new Vector4() }, sceneKey = { value: new Vector3() }
  const sceneEdge = { value: new Vector4() }, sceneDirection = { value: new Vector3() }
  function apply(settings: RenderSettings) {
    const scene = settings.mode === 'fabric' && settings.scene ? catalog.scenes[settings.scene] : undefined
    sceneAmbient.value.w = scene ? 1 : 0
    if (scene) {
      sceneAmbient.value.set(...scene.ambient as [number, number, number], 1)
      sceneKey.value.fromArray(scene.key); sceneDirection.value.fromArray(scene.direction)
      sceneEdge.value.set(...scene.edge as [number, number, number], scene.bounce)
    }
    lighting.value.set(settings.ambient, settings.keyLight, settings.exposure, settings.warmth * catalog.overallWarmthScale)
    lightTints.value.set(settings.ambientWarmth * catalog.lightWarmthScale, settings.keyWarmth * catalog.lightWarmthScale)
    if (settings.keyAzimuth === catalog.presets.default.keyAzimuth && settings.keyElevation === catalog.presets.default.keyElevation) {
      keyDirection.value.set(0.45, 0.72, 0.53).normalize()
    } else {
      const azimuth = settings.keyAzimuth * Math.PI / 180
      const elevation = settings.keyElevation * Math.PI / 180
      const horizontal = Math.cos(elevation)
      keyDirection.value.set(horizontal * Math.sin(azimuth), Math.sin(elevation), horizontal * Math.cos(azimuth))
    }
    textureOnly.value = settings.textureOnly
    clothAmount.value = settings.mode === 'fabric' ? settings.clothStrength / 100 : -1
    transmission.value = settings.mode === 'fabric' && !settings.textureOnly ? settings.transmission / 100 : 0
  }
  apply(normalizeRenderSettings(null))
  return {
    apply,
    setProportions(width: number, depth: number) { inverseScale.value.set(100 / width, 1, 100 / depth) },
    setBounds({ min, max }: Box3, radius: number) {
      const halfWidth = (max.x - min.x) * 0.5
      const scale = halfWidth > 1e-6 ? halfWidth : Math.max(radius, 1e-4)
      clothField.value.set((min.x + max.x) * 0.5, (min.y + max.y) * 0.5 - (max.y - min.y) * 0.025, (min.z + max.z) * 0.5, 1 / scale)
    },
    material: (texture: Texture, mask?: BacklightMask) => new ShaderMaterial({
      side: DoubleSide,
      uniforms: { diffuseTexture: { value: texture }, sceneAmbient, sceneKey, sceneEdge, sceneDirection, lighting, lightTints, keyDirection, textureOnly, clothAmount, clothField, transmission, inverseScale,
        regionTexture: { value: mask?.texture ?? null }, regionSlot: { value: new Vector2(mask?.profile.channel ?? -1, mask?.profile.maxUvV ?? 0) } },
      vertexShader: `
        uniform vec4 clothField;
        uniform vec3 inverseScale;
        varying vec3 fieldPos;
        varying vec2 previewUv;
        varying vec3 previewNormal;
        void main() {
          previewUv = uv;
          previewNormal = normal * inverseScale;
          fieldPos = (position - clothField.xyz) * clothField.w;
          gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
        }
      `,
      // Mirror the textured branch of WinUI's Preview.hlsl. Only the final output is encoded.
      fragmentShader: `
        uniform sampler2D diffuseTexture;
        uniform sampler2D regionTexture;
        uniform vec2 regionSlot;
        uniform vec4 sceneAmbient, sceneEdge;
        uniform vec3 sceneKey, sceneDirection;
        uniform float transmission;
        uniform vec4 lighting;
        uniform vec2 lightTints;
        uniform vec3 keyDirection;
        uniform bool textureOnly;
        uniform float clothAmount;
        varying vec3 fieldPos;
        varying vec2 previewUv;
        varying vec3 previewNormal;
        vec3 tint(float warmth) { return vec3(1.0 + warmth, 1.0, 1.0 - warmth); }
        ${clothShader}
        void main() {
          vec3 color = texture2D(diffuseTexture, previewUv).rgb;
          if (!textureOnly && clothAmount >= 0.0) {
            // Row 2 is the camera's backward axis in world space, also used by WinUI.
            vec3 viewDir = vec3(viewMatrix[0][2], viewMatrix[1][2], viewMatrix[2][2]);
            float amount = 0.0;
            if (transmission > 0.0 && regionSlot.x >= 0.0)
              amount = transmission * clothRegionWeight(texture2D(regionTexture, previewUv).rgb, regionSlot.x, previewUv.y, regionSlot.y);
            color = sceneAmbient.w > 0.5 ? shadeScene(color, previewNormal, viewDir, fieldPos, clothAmount, lighting.z, amount) : shadeCloth(color, previewNormal, viewDir, fieldPos, clothAmount, lighting.z, amount);
          } else if (!textureOnly) {
            float diffuse = clamp(dot(normalize(previewNormal), keyDirection), 0.0, 1.0);
            vec3 illumination = lighting.x * tint(lightTints.x) + (diffuse * lighting.y) * tint(lightTints.y);
            color *= illumination * exp2(lighting.z) * tint(lighting.w);
          }
          gl_FragColor = vec4(clamp(color, 0.0, 1.0), 1.0);
          #include <colorspace_fragment>
        }
      `,
    }),
  }
}
