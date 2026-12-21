// PJ
// TODO - get FOV and screenwidth info from the hardware directly? Or at least from the Fove Interface object?

using System;
using UnityEngine;

namespace VisSim
{
    
    public class myBlur : LinkableBaseEffect
    {

        // Acuity loss in logMAR, the scale acuity charts use: 0 is 20/20 (30 cycles per
        // degree), 1 is 20/200 (3 cpd), 2 is 20/2000 (0.3 cpd), and each 0.1 is one chart
        // line. This replaced maxCPD, which held 30 minus the acuity in cycles per degree.
        // Linear in cycles per degree, the first 60% of that slider stayed finer than a
        // 1920 px screen spanning 80 degrees can show (12 cpd), so it drew nothing.
        public const float MaxLogMAR = 2f;
        private const double NormalCPD = 30.0;
        [Range(0f, MaxLogMAR)]
        public float logMAR = 0f;

        /// <summary>The logMAR a value of the old maxCPD field stood for.</summary>
        public static float LogMarFromMaxCPD(float maxCPD)
        {
            double cpd = NormalCPD - maxCPD;
            if (cpd <= NormalCPD * Math.Pow(10.0, -MaxLogMAR)) return MaxLogMAR;
            return Mathf.Clamp((float)Math.Log10(NormalCPD / cpd), 0f, MaxLogMAR);
        }

        // amount of blurring (in computer/kernel-size units)
        [Linkable, Range(0.001f, 10.0f)]
        public float kernalSigma = 3.0f;
        public float getkernalSigma() { return kernalSigma; } // make kernalSigma readonly

        // internal
        private bool halfResolution;
        // Pixels. From here on the blurred image holds no detail that half resolution would lose.
        private const float HALF_RESOLUTION_SIGMA = 6f;
        [Range(0.0f, 10.0f)]
        private float blurSize = 1.0f;
        private const float MAX_KERNAL_SIGMA = 20f;
        private int kernelSize;
        private float[] floatArray;

        private float _old_kernalSigma = 3.0f;
        private float _old_logMAR = float.NaN;
        private float _old_pixelsPerDegree;
        private static bool _warnedCap;

        // Use this for initialization
        public new void OnEnable()
        {
            // logMAR is not reset here. It is the user's setting, and resetting it on
            // enable meant switching blur off and on again forgot it.
            computeBlurKernel();

            // call base method to enable effect
            base.OnEnable();
        }

        private void computeBlurKernel()
        {
            // init
            // compute kernalSigma from the screen's physical size and the viewing distance
            float pixel_per_dg = ViewingGeometry.PixelsPerDegree;

            // The acuity in cycles per degree. The conversion is kept out of logMAR itself: the
            // UI, the profile and the saved settings all read that field.
            double cpd = NormalCPD * Math.Pow(10.0, -logMAR);

            double sigma = 1 / (2 * Math.PI * cpd);
            sigma = Math.Sqrt(2 * Math.Log(2)) * sigma; // scale so that cutoff specifies 50 % decrement(otherwise will be targetting 60.7 %)
            sigma = sigma * pixel_per_dg; // convert to pixels
            if (sigma > MAX_KERNAL_SIGMA && !_warnedCap)
            {
                // The kernel is bounded by the shader's 100 taps. On a display with many pixels
                // per degree the strongest settings reach that bound and stop getting blurrier.
                _warnedCap = true;
                double capLogMar = Math.Log10(NormalCPD * 2 * Math.PI * MAX_KERNAL_SIGMA /
                                              (Math.Sqrt(2 * Math.Log(2)) * pixel_per_dg));
                Debug.LogWarning($"[myBlur] logMAR {logMAR:0.00} needs a {sigma:0.#} px blur at " +
                                 $"{pixel_per_dg:0.#} px per degree; the blur stops at {MAX_KERNAL_SIGMA} px, " +
                                 $"which is logMAR {capLogMar:0.00} on this display.");
            }
            kernalSigma = (float)Math.Min(sigma, MAX_KERNAL_SIGMA);
            //Debug.Log("kernalSigma: " + kernalSigma);

            // set Gaussian kernel. Odd, so it is centred: an even width put the image half a
            // pixel off at every blur level where 4 sigma + 1 rounded to an even number.
            //
            // A strong blur runs at half resolution: at the cap that is 41 taps on a quarter of
            // the pixels where it was 81 on all of them, twice. Averaging 2x2 pixels is itself a
            // blur with a variance of a quarter pixel, so the kernel supplies the rest.
            halfResolution = kernalSigma >= HALF_RESOLUTION_SIGMA;
            float kernelSigma = halfResolution ? 0.5f * Mathf.Sqrt(kernalSigma * kernalSigma - 0.25f) : kernalSigma;
            kernelSize = 2 * (int)Mathf.Round(2.0f * kernelSigma) + 1;
            float[] gaussianKernel = GaussianKernel(kernelSigma, kernelSize, true);
            floatArray = new float[100];
            for (int i = 0; i < kernelSize; i++)
            {
                floatArray[i] = gaussianKernel[i];
            }

            // store values so we know whether the effect has been updated
            _old_kernalSigma = kernalSigma;
            _old_logMAR = logMAR;
            _old_pixelsPerDegree = pixel_per_dg;
        }

        /// <summary>
        /// Procedural gaussian kernel. More accurate than the const ones below, but it takes time to create it.
        /// </summary>
        /// <param name="sigma">Variance, not the square</param>
        /// <param name="size">(HALF) Width or length of the kernel</param>
        /// <param name="normalize">Weither the kernel must be normalized</param>
        /// <returns>Gaussian kernel</returns>
        private static float[] GaussianKernel(float sigma, int size, bool normalize = true)
        {
            float[] kernel = new float[size];

            float sigmaSqr2 = sigma * sigma * 2f;
            float sigmaSqr2piInv = 1f / Mathf.Sqrt((float)Math.PI * sigmaSqr2);

            int k = size / 2;

            for (int i = 0; i < size; i++)
            {
                int ki = i - k;
                float exp = Mathf.Exp(-((ki*ki) / sigmaSqr2));
                kernel[i] = sigmaSqr2piInv * exp;
            }

            if (normalize)
            {
                float sum = 0f;
                foreach (float f in kernel)
                    sum += f;

                for (int i = 0; i < kernel.Length; i++)
                    kernel[i] /= sum;
            }

            return kernel;
        }

        // Update is called once per frame
		protected override void OnUpdate()
        {
        }

        // Called by camera to apply image effect
        protected override void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            // Update the kernel when the setting changes, and when the pixels per degree change:
            // another monitor (F3), or a new viewing distance or screen width in the Display tab.
            if (kernalSigma != _old_kernalSigma || logMAR != _old_logMAR ||
                ViewingGeometry.PixelsPerDegree != _old_pixelsPerDegree)
            {
                computeBlurKernel();
            }

            // set shader params
            Material.SetVector("_Parameter", new Vector4(blurSize, -blurSize, 0.0f, 0.0f));
            Material.SetFloatArray("_myCurve", floatArray);
            Material.SetInt("_kernelSize", kernelSize);


            source.filterMode = FilterMode.Bilinear;
            if (halfResolution)
            {
                int w = Mathf.Max(1, source.width / 2), h = Mathf.Max(1, source.height / 2);
                RenderTexture a = RenderTexture.GetTemporary(w, h, 0, source.format);
                RenderTexture b = RenderTexture.GetTemporary(w, h, 0, source.format);
                a.filterMode = b.filterMode = FilterMode.Bilinear;
                Graphics.Blit(source, a);
                Graphics.Blit(a, b, Material, 0);
                Graphics.Blit(b, a, Material, 1);
                Material.SetTexture("_Sharp", source); // for its alpha
                Graphics.Blit(a, destination, Material, 2);
                RenderTexture.ReleaseTemporary(a);
                RenderTexture.ReleaseTemporary(b);
                return;
            }

            // One vertical pass, then one horizontal pass straight into the destination. The
            // "downsample" copy used to be made with pass 0, which is the vertical blur, and
            // pass 0 then ran again: the vertical sigma was sqrt(2) times the horizontal one,
            // so the simulated acuity was wrong vertically, at the cost of two extra blits.
            RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            rt.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, rt, Material, 0);
            Graphics.Blit(rt, destination, Material, 1);
            RenderTexture.ReleaseTemporary(rt);
        }

		protected override string GetShaderName()
		{
			return "Hidden/myBlur";
		}
    }
}
