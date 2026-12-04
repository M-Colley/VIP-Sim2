// Based on the "Base Effect" by Thomas Hourdel: http://www.thomashourdel.com

namespace VisSim
{
	using UnityEngine;

	[RequireComponent(typeof(Camera))]
	[AddComponentMenu("")]
	public class BaseEffect : MonoBehaviour
	{
		public Shader Shader;
		public Shader ShaderSafe
		{
			get
			{
				if (Shader == null)
					Shader = Shader.Find(GetShaderName());

				return Shader;
			}
		}

		protected Material m_Material;
		public Material Material
		{
			get
			{
				if (m_Material == null)
				{
					m_Material = new Material(ShaderSafe);
					m_Material.hideFlags = HideFlags.HideAndDontSave;
				}

				return m_Material;
			}
		}

		protected virtual void Start()
		{

			// Disable the image effect if the shader can't run on the users graphics card
			if (!ShaderSafe || !Shader.isSupported)
			{
				Debug.LogWarning("The shader is null or unsupported on this device");
				enabled = false;
			}
		}

		protected virtual void OnDisable()
		{
			if (m_Material)
				DestroyImmediate(m_Material);

			m_Material = null;
		}

		public void Apply(Texture source, RenderTexture destination)
		{
			if (source is RenderTexture)
			{
				OnRenderImage(source as RenderTexture, destination);
				return;
			}

			RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height);
			Graphics.Blit(source, rt);
			OnRenderImage(rt, destination);
			RenderTexture.ReleaseTemporary(rt);
		}

		protected virtual void OnRenderImage(RenderTexture source, RenderTexture destination) { }

		protected virtual string GetShaderName() { return "null"; }

		// Mean scintillation rate of migraine aura, matched against a flickering stimulus over
		// 36 auras: Crotogino, Feindel & Wilkinson (2001), Headache 41:40-48,
		// doi:10.1046/j.1526-4610.2001.111006040.x.
		public const float AuraScintillationHz = 17.8f;

		// Seed for the hash noise of a scintillating effect, changing hz times a second.
		// The noise hashes uv + seed, so any change in the seed draws a new, uncorrelated field.
		// A seed advanced by Time.deltaTime therefore redrew the noise on every rendered frame:
		// the flicker ran at the frame rate, 60 Hz on one display and 144 Hz on another, and
		// above flicker fusion it read as a grey veil. Consecutive steps are 0.618 apart, far
		// enough to decorrelate the hash; the modulo keeps the seed small for half precision.
		public static float SteppedSeed(float timeSeconds, float hz)
		{
			double step = System.Math.Floor((double)timeSeconds * hz);
			return (float)((step * 0.6180339887498949) % 97.0);
		}
	}
}
