using UnityEngine;
using System.Collections;

/*
 * todo? Don't bother with using intermediate rendertexture if using pre-generated textures (i.e., if not in AR mode) ?
 * 
 * OLD:
 * 
 * Avoiding the pink screen of doom:
 * 
 * Note that the shader isn't attached to a game object at compile time, and so won't be included in any builds.
 * 
 * To resolve this, go to Edit -> Project Settings -> Graphics and add the myMipMapBlur shader to the list of Always Included Shaders.
 * 
 * */

#if UNITY_EDITOR
using UnityEditor;
#endif

//TODO: appears to slightly darken the image?? unsure why??

namespace VisSim
{
	public class myFieldLoss : LinkableBaseEffect
    {

        private string dummy = "";
        
        // overlay texture
        [LinkableAttribute]
        public Texture2D overlayTexture = null; // for display purposes only (NB: should ideally be readonly)

        // Distance from the point of gaze to the middle of the patch's soft edge, in degrees of
        // visual angle, through ViewingGeometry. It replaced overlayScale, a fraction of the
        // screen that stretched the patch to the screen's shape and changed size with it.
        [Linkable, Range(0f, MaxRadiusDeg), Tooltip("Radius of the central loss, degrees of visual angle.")]
        public float radius_deg = 5f;

        /// <summary>Largest radius the slider and a profile can set, in degrees.</summary>
        public const float MaxRadiusDeg = 60f;

        /// <summary>
        /// Radius of the default overlay (Resources/macular-degeneration.jpg) at which its blur
        /// weight is half its maximum, as a fraction of the texture's side, on the linear values
        /// the shader reads. The weight rises from 10% at 0.52 of this radius to 90% at 1.46 of
        /// it and is complete at 1.62. FieldLossGeometryTests measures it from the imported
        /// texture again.
        /// </summary>
        public const float OverlayHalfRadius = 0.1626f;

        /// <summary>
        /// The overlay's size as a fraction of an image <paramref name="width"/> by
        /// <paramref name="height"/> pixels, per axis, so that the patch is round on screen and
        /// its half-weight radius is <paramref name="radiusDeg"/> degrees of visual angle.
        /// </summary>
        public static Vector2 OverlayScaleFor(float radiusDeg, float pixelsPerDegree, int width, int height)
        {
            float side = Mathf.Max(0f, radiusDeg) * Mathf.Max(0f, pixelsPerDegree) / OverlayHalfRadius;
            return new Vector2(side / Mathf.Max(1, width), side / Mathf.Max(1, height));
        }

        /// <summary>
        /// The radius in degrees that replaces a former overlayScale. That scale stretched the
        /// overlay to the screen's shape, so it drew an ellipse; this is the radius of the circle
        /// with the same area, on a <paramref name="width"/> by <paramref name="height"/> pixel
        /// screen at <paramref name="pixelsPerDegree"/>.
        /// </summary>
        public static float RadiusDegFromOverlayScale(float overlayScale, int width, int height, float pixelsPerDegree)
        {
            if (pixelsPerDegree <= 0f) return 0f;
            float r = OverlayHalfRadius * Mathf.Max(0f, overlayScale) *
                      Mathf.Sqrt((float)Mathf.Max(1, width) * Mathf.Max(1, height)) / pixelsPerDegree;
            return Mathf.Min(r, MaxRadiusDeg);
        }

        /// <summary>A former overlayScale in degrees, at this screen and viewing geometry.</summary>
        public static float RadiusDegFromOverlayScale(float overlayScale) =>
            RadiusDegFromOverlayScale(overlayScale, Screen.width, Screen.height, ViewingGeometry.PixelsPerDegree);

        private Texture2D _oldOverlayTexture = null; // for checking for updates
        private float numLevelsOfBlur;
        private RenderTexture rt; // temporary render texture for generating mipmaps

        protected void Awake()
        {
            base.Start();

            // The intermediate texture is allocated on first use, at the size of the image it is
            // given; see EnsureTarget. This only sets the blur depth the Material starts with.
            numLevelsOfBlur = LevelsOfBlur(Screen.width, Screen.height);
            
            // generate a default overlay
			//Texture2D defaultOverlay = (Texture2D)Resources.Load("blob2d_1024", typeof(Texture2D));
			overlayTexture = (Texture2D)Resources.Load("macular-degeneration", typeof(Texture2D));
        }

        public new void OnEnable()
        {
            base.OnEnable();
        }

        public new void OnDisable()
        {
            base.OnDisable();

            _oldOverlayTexture = null; // important to force regeneration of Material on re-enable
            ReleaseTarget();           // nothing to hold while switched off
        }

        private static float LevelsOfBlur(int w, int h)
        {
            // The deepest mip averages the same share of the frame at every resolution: level 9
            // at 1920 pixels, 10 at 3840. This was a floored natural logarithm, so 2560 and
            // 3440 pixel screens differed by a factor of two in blur.
            return Mathf.Max(1f, Mathf.Log(Mathf.Max(w, h, 1), 2f) - 1.9f);
        }

        /// <summary>
        /// The mip chain this effect blurs with, at the size and format of the image it is given.
        ///
        /// It used to be made once in Awake, from Screen, rounded to the closest power of two
        /// in 8-bit linear: 2560x1440 became 2048x1024, so the whole picture -- the healthy
        /// field included -- was squeezed through a smaller, anisotropic texture and came out
        /// soft, shadows banded, and the size never followed a resolution change. Mip chains
        /// on non-power-of-two textures are supported on every graphics API this ships on.
        /// Allocating on first use also stops the effect holding the texture while it is off.
        /// </summary>
        private void EnsureTarget(RenderTexture source)
        {
            if (rt != null && rt.width == source.width && rt.height == source.height &&
                rt.format == source.format) return;
            ReleaseTarget();

            var desc = source.descriptor;
            desc.depthBufferBits = 0;
            desc.msaaSamples = 1;
            desc.useMipMap = true;
            desc.autoGenerateMips = true;
            // Trilinear: the shader asks for levels between two mips, and without it the soft
            // edge steps from one to the next.
            rt = new RenderTexture(desc) { filterMode = FilterMode.Trilinear };
            rt.Create();

            numLevelsOfBlur = LevelsOfBlur(source.width, source.height);
            if (Material != null) Material.SetFloat("_MaxLODlevel", numLevelsOfBlur);
        }

        private void SetOverlay()
        {
            if (_oldOverlayTexture == overlayTexture) return;
            Material.SetFloat("_MaxLODlevel", numLevelsOfBlur);
            Material.SetTexture("_Overlay", overlayTexture);
            _oldOverlayTexture = overlayTexture;
        }

        private void ReleaseTarget()
        {
            if (rt == null) return;
            rt.Release();
            DestroyImmediate(rt);
            rt = null;
        }

        protected override void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            EnsureTarget(source);
            SetOverlay(); // enabled after this frame's Update, the mask would still be the default white

            // blit whole camera image into an intermediate rendertexture (rt), at which point mipmaps will be generated
            Graphics.Blit(source, rt);

            // Sized in pixels of the image it is drawn over, so it is set here, per image.
            Material.SetVector("_OverlayScale",
                OverlayScaleFor(radius_deg, ViewingGeometry.PixelsPerDegree, source.width, source.height));

            // Blit onto screen, at which point mipmapblur shader will be applied
			Graphics.Blit(rt, destination, Material, 0);
        }

        // Update is called once per frame
		protected override void OnUpdate()
        {
            SetOverlay();

            // Gaze-contingent
            Vector2 xy_norm = GazeTracker.GetInstance.xy_norm;
            Material.SetFloat("_MouseX", 1 - xy_norm.x); // Why 1-x???
            Material.SetFloat("_MouseY", xy_norm.y);
            //Debug.Log ("Setting position: " + ((-pos.x+1f)/2f) );

        }

        protected void OnDestroy()
        {
            ReleaseTarget();
        }
        protected override string GetShaderName()
        {
            return "Hidden/VisSim/myFieldLoss";
        }

    }
}
