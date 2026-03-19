Shader "FX/Hologram Shader"
{
	Properties
	{
		_Color("Color", Color) = (0, 1, 1, 1)
		_MainTex("Base (RGB)", 2D) = "white" {}
		_AlphaTexture("Alpha Mask (R)", 2D) = "white" {}
		_Opacity("Opacity", Range(0.0, 1.0)) = 0.8

		_Scale("Alpha Tiling", Float) = 3
		_ScrollSpeedV("Alpha scroll Speed", Range(0, 5.0)) = 1.0

		_GlowIntensity("Glow Intensity", Range(0.01, 2.0)) = 0.6

		_GlitchSpeed("Glitch Speed", Range(0, 50)) = 50.0
		_GlitchIntensity("Glitch Intensity", Range(0.0, 0.1)) = 0
	}

	SubShader
	{
		Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

		Pass
		{
			Name "Forward"
			Tags { "LightMode" = "UniversalForward" }

			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			Cull Off

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			struct Attributes
			{
				float4 positionOS : POSITION;
				float2 uv         : TEXCOORD0;
				float3 normalOS   : NORMAL;
			};

			struct Varyings
			{
				float4 positionHCS : SV_POSITION;
				float2 uv          : TEXCOORD0;
				float3 viewPos     : TEXCOORD1;
				float3 worldNormal : TEXCOORD2;
				float3 worldPos    : TEXCOORD3;
			};

			CBUFFER_START(UnityPerMaterial)
				half4 _Color;
				float4 _MainTex_ST;
				half _Scale;
				half _ScrollSpeedV;
				half _GlowIntensity;
				half _GlitchSpeed;
				half _GlitchIntensity;
				half _Opacity;
			CBUFFER_END

			TEXTURE2D(_MainTex);
			SAMPLER(sampler_MainTex);
			TEXTURE2D(_AlphaTexture);
			SAMPLER(sampler_AlphaTexture);

			Varyings vert(Attributes IN)
			{
				Varyings OUT;

				float3 positionOS = IN.positionOS.xyz;
				positionOS.z += sin(_Time.y * _GlitchSpeed * 5.0 * IN.positionOS.y) * _GlitchIntensity;

				float3 worldPos = TransformObjectToWorld(positionOS);
				OUT.positionHCS = TransformWorldToHClip(worldPos);
				OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
				OUT.viewPos = TransformWorldToView(worldPos);
				OUT.worldNormal = TransformObjectToWorldNormal(IN.normalOS);
				OUT.worldPos = worldPos;

				return OUT;
			}

			half4 frag(Varyings IN) : SV_Target
			{
				float2 alphaUV = IN.viewPos.xy * _Scale;
				alphaUV.y += _Time.y * _ScrollSpeedV;

				half4 alphaColor = SAMPLE_TEXTURE2D(_AlphaTexture, sampler_AlphaTexture, alphaUV);
				half4 pixelColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);

				half3 normalWS = normalize(IN.worldNormal);
				half3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.worldPos));
				half rim = 1.0h - saturate(dot(viewDirWS, normalWS));

				half3 baseColor = dot(pixelColor.rgb, pixelColor.rgb) > 0.0001h ? pixelColor.rgb : half3(1.0h, 1.0h, 1.0h);
				half alpha = saturate(max(alphaColor.r, 0.25h) * _Color.a * _Opacity);

				half3 hologram = baseColor * _Color.rgb * (rim + _GlowIntensity);
				return half4(hologram, alpha);
			}
			ENDHLSL
		}
	}

	FallBack Off
}