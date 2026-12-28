#ifndef REGATTA_PAINT
#define REGATTA_PAINT
#include "UnityCG.cginc"

// Pigment fields are continuous in object space; no mesh UVs or texture loads.
float prHash(float2 xy)
{
    float3 p=frac(float3(xy.xyx)*.1031);
    p+=dot(p,p.yzx+33.33);
    return frac((p.x+p.y)*p.z);
}
float prNoise(float2 xy)
{
    float2 i=floor(xy), f=frac(xy);
    f=f*f*(3.0-2.0*f);
    return lerp(lerp(prHash(i),prHash(i+float2(1,0)),f.x),
                lerp(prHash(i+float2(0,1)),prHash(i+1),f.x),f.y);
}
float2 prTurn(float2 p) {return float2(.80*p.x-.60*p.y, .60*p.x+.80*p.y);}
half3 prLinear(half3 c)
{
    #ifdef UNITY_COLORSPACE_GAMMA
    return c;
    #else
    return GammaToLinearSpace(c);
    #endif
}
float prStripe(float s, float halfWidth, float feather)
{
    return 1.0-smoothstep(halfWidth,halfWidth+feather,abs(s));
}
#endif
