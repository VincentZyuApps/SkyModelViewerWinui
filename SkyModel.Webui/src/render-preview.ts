import { ShaderMaterial, DoubleSide, Vector4, type Texture } from 'three'
import { normalizeRenderSettings, type RenderSettings } from './render-settings'

export function createTexturePreview() {
  // All textured viewports use the same mutable uniforms, even when their materials are re-created.
  const lighting = { value: new Vector4() }
  const textureOnly = { value: false }
  function apply(settings: RenderSettings) {
    lighting.value.set(settings.ambient, settings.keyLight, settings.exposure, settings.warmth * 0.0012)
    textureOnly.value = settings.textureOnly
  }
  apply(normalizeRenderSettings(null))
  return {
    apply,
    material: (texture: Texture) => new ShaderMaterial({
      side: DoubleSide,
      uniforms: { diffuseTexture: { value: texture }, lighting, textureOnly },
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
        uniform bool textureOnly;
        varying vec2 previewUv;
        varying vec3 previewNormal;
        void main() {
          vec3 color = texture2D(diffuseTexture, previewUv).rgb;
          if (!textureOnly) {
            vec3 direction = normalize(vec3(0.45, 0.72, 0.53));
            float diffuse = max(dot(normalize(previewNormal), direction), 0.0);
            color *= (lighting.x + diffuse * lighting.y) * exp2(lighting.z);
            color *= vec3(1.0 + lighting.w, 1.0, 1.0 - lighting.w);
          }
          gl_FragColor = vec4(clamp(color, 0.0, 1.0), 1.0);
          #include <colorspace_fragment>
        }
      `,
    }),
  }
}
