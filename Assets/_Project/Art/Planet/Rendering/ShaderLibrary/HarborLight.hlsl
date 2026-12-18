#ifndef TOWER_HARBOR_LIGHT
#define TOWER_HARBOR_LIGHT
// xyz = morning, sunset and night. Zero keeps the original art direction.
float4 _TowerHarborLight;

float3 HarborKey(float3 original)
{
    if (_TowerHarborLight.w == 0) return original;
    float3 key = float3(-.60, .65, .62) * _TowerHarborLight.x
               + float3(-.97, .24, .13) * _TowerHarborLight.y
               + float3(.58, .76, .30) * _TowerHarborLight.z;
    return mul((float3x3)UNITY_MATRIX_I_V, normalize(key));
}

// Building paints are sRGB here. Retain enough sky fill on the shaded hemisphere
// to distinguish the three roof palettes when the globe has been rotated.
half3 HarborPaint(half3 c, float key, float side, float rim)
{
    half3 w = _TowerHarborLight.xyz;
    half3 shade = half3(.77,.887,1.055)*w.x + half3(.78,.63,.76)*w.y + half3(.43,.51,.75)*w.z;
    half3 sun = half3(1.18,1.105,1.01)*w.x + half3(1.33,1.04,.74)*w.y + half3(.70,.79,1.04)*w.z;
    float light = smoothstep(-.32,.84,key) * smoothstep(-.86,.42,side);
    // Tighter sunlight, with cool skylight and a soft bounce on the shaded side.
    float daylight = smoothstep(-.15,.74,key) * smoothstep(-.65,.39,side);
    light = lerp(light, daylight, w.x);
    c *= lerp(shade,sun,light);
    c += w.x * half3(.034,.044,.065) * (1-light) * (.65+.35*rim);
    c += half3(.18,.078,.014) * w.y * smoothstep(.48,.98,side) * (.3+.7*rim);
    c += half3(.015,.027,.084)*w.z*(.5 + .5*rim);
    return c;
}
#endif
