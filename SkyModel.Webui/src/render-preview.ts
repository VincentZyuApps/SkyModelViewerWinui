import { ShaderMaterial, DoubleSide, Vector2, Vector3, Vector4, type Texture } from 'three'
import { normalizeRenderSettings, type RenderSettings } from './render-settings'
import catalog from './render-lighting.json'

export function createTexturePreview() {
  // All textured viewports use the same mutable uniforms, even when their materials are re-created.
  const lighting = { value: new Vector4() }
  const lightTints = { value: new Vector2() }
  const keyDirection = { value: new Vector3() }
  const textureOnly = { value: false }
  function apply(settings: RenderSettings) {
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
  }
  apply(normalizeRenderSettings(null))
  return {
    apply,
    material: (texture: Texture) => new ShaderMaterial({
      side: DoubleSide,
      uniforms: { diffuseTexture: { value: texture }, lighting, lightTints, keyDirection, textureOnly },
      vertexShader: `
        varying vec2 previewUv;
        varying vec3 previewNormal;
        void main() {
          previewUv = uv;
          previewNormal = normal;
          gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
        }
      `,
      // Mirror the textured branch of WinUI's Preview.hlsl. Only the final output is encoded.
      fragmentShader: `
        uniform sampler2D diffuseTexture;
        uniform vec4 lighting;
        uniform vec2 lightTints;
        uniform vec3 keyDirection;
        uniform bool textureOnly;
        varying vec2 previewUv;
        varying vec3 previewNormal;
        vec3 tint(float warmth) { return vec3(1.0 + warmth, 1.0, 1.0 - warmth); }
        void main() {
          vec3 color = texture2D(diffuseTexture, previewUv).rgb;
          if (!textureOnly) {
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
