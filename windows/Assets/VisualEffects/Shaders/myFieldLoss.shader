Shader "Hidden/VisSim/myFieldLoss"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Overlay("Overlay Texture", 2D) = "white" {}
        _LODlevel("LOD level", Float) = 0.0
        _MaxLODlevel("Max LOD level", Float) = 0.0
        _MouseX("Mouse X Position (Normalized 0 to 1)", Float) = 0.0
        _MouseY("Mouse Y Position (Normalized 0 to 1)", Float) = 0.0
        _ViewDist_m("Viewing distance in meters", Float) = 2.4815
        _OverlayScale("Overlay size, fraction of the image (x, y)", Vector) = (1, 1, 0, 0)
        _DarkenAmount("Darken Amount", Float) = 1.0
        _StarIntensity("Star Intensity", Float) = 1.0
        _StarSpeed("Star Speed", Float) = 1.0
    }
    
    SubShader
    {
        AlphaTest Off
        Cull Back
        Lighting Off
        Tags { "Queue"="Overlay+1" "RenderType"="Transparent" "IgnoreProjector"="True"}
        // Must be Blend Off: this is a full-screen image effect, so the blit REPLACES
        // the target rather than compositing onto it. With SrcAlpha OneMinusSrcAlpha the
        // output alpha became a*a + dst.a*(1-a), which made the effect depend on whatever
        // happened to be in the destination. VIP-Sim is composited by DWM from the
        // window's own per-pixel alpha, so when this was the only enabled effect it blitted
        // into the fresh, fully transparent backbuffer, the (1-a) term vanished, and alpha
        // collapsed to a^2 -- the whole simulation disappeared. Enabling a second effect
        // moved this blit into an intermediate RenderTexture whose alpha was already ~1,
        // which restored the missing term and made it look like the effect only worked in
        // company. Measured, before: a=0.25 out 0.07, a=0.51 out 0.26, a=0.89 out 0.79.
        Blend Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            
            #pragma vertex vert // Tells the cg to use a vertex-shader called vert    
            #pragma fragment frag // Tells the cg to use a fragment-shader called frab
            #include "UnityCG.cginc"
            #include "./OVShelperFuncs.cginc"

            sampler2D _MainTex;
            half4 _MainTex_ST;
            sampler2D _Overlay;
            half4 _Overlay_ST;
            float _LODlevel;
            float _MaxLODlevel;
            half _MouseX, _MouseY;
            float _ViewDist_m;
            float4 _OverlayScale;
            float _DarkenAmount;
            float _StarIntensity;
            float _StarSpeed;

            struct appdata_t {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv[2] : TEXCOORD0;
                float4 vertexPos : SV_POSITION;
            };


            v2f vert(appdata_t v)
            {
                v2f o;

                // basic info
                o.vertexPos = UnityObjectToClipPos(v.vertex);
                o.uv[0] = v.texcoord.xy;
                o.uv[1] = v.texcoord.xy;

                return o;
            };

            float random(float inx, float iny)
            {
                return frac(sin(dot(float2(inx, iny), float2(12.9898, 78.233))) * 43758.5453123);
            }

            
            float hash21(float2 p)
            {
                p = fmod(p * float2(123.34, 345.45), 1.0);
                p += dot(p, p + 34.56);
                return fmod(p.x * p.y, 1.0);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // correct mouse y-coordinates if on a platform where '0' is the top (e.g., Direct3D-like)
                #if UNITY_UV_STARTS_AT_TOP
                    _MouseY = 1.0 - _MouseY;
                #endif

                // values to convert rgb to grayscale from:
                // Foley et al, "Computer Graphics: Principles and Practice"
                const float4 rgb2grey = float4(0.299, 0.587, 0.114, 1.0);

                // Calculate mouse offset
                float2 mousePos = float2(_MouseX, _MouseY);
                float2 centerPos = half2(0.5, 0.5);

                // Calculate scaled UV coordinates centered around the mouse position
                // The overlay's size as a fraction of the image, per axis: myFieldLoss.OverlayScaleFor
                // sets it from radius_deg so the patch is round on any screen shape. Floored: a
                // radius of 0 gives a scale of 0, and dividing by it gave NaN UVs.
                float2 overlayScale = max(_OverlayScale.xy, 1e-3);
                float2 normalizedMousePos = centerPos + (mousePos - centerPos) / overlayScale;
                float2 scaledUV = (i.uv[0] - centerPos) / overlayScale + normalizedMousePos;

                // Clamp UV coordinates to prevent repetition
                scaledUV = clamp(scaledUV, 0.0, 1.0);

                // Fetch sample from degradation map
                float4 degradation = tex2D(_Overlay, scaledUV); 
                // The overlay is a mask and is read as linear values. A Linear-space project
                // (Windows) decodes the sRGB texture when sampling it; a Gamma-space one (macOS)
                // does not, so it is decoded here. Without this the patch on macOS was weaker at
                // its centre with a softer edge, and the peripheral loss also blurred the centre.
                #ifdef UNITY_COLORSPACE_GAMMA
                    degradation.rgb = GammaToLinearSpace(degradation.rgb);
                #endif
                float w = 1.0 - saturate(degradation.x * rgb2grey.x + degradation.y * rgb2grey.y + degradation.z * rgb2grey.z);


                // Copy over view texture uv coordinates and
                // map the bias term from [0-1] to [0-min_lod] where min_lod is
                // the coarsest mipmap level
                float lodBias = saturate(w) * _MaxLODlevel - 1;
                lodBias = max(0.0, lodBias); // Clamp to prevent negative LOD
                float4 bias_uv = float4(i.uv[0], 0.0, lodBias);
                half4 pixel = tex2Dlod(_MainTex, float4(i.uv[0], 0.0, 0.0));
                return saturate(filteredAt(pixel, tex2Dlod(_MainTex, bias_uv))); // Clamp final color to [0,1]

            }

            ENDCG
        }
    }
}
