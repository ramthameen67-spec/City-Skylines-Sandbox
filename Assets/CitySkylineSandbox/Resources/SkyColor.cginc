#ifndef CITY_SKY
#define CITY_SKY
float _Day; float3 _SunDir;
float Hash(float2 p) { return frac(sin(dot(p, float2(12.99, 78.23))) * 43758.5); }
float VNoise(float2 p) {
  float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
  return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
}
float3 SkyColor(float3 d) {
  float3 haze = float3(.99, .74, .5);
  float3 c = lerp(haze, float3(.22, .42, .75), saturate(d.y * 3.2));
  if (d.y > 0) {
    float2 q = d.xz / (d.y + .12) * 1.6;
    float k = VNoise(q) * .55 + VNoise(q * 2.7) * .3 + VNoise(q * 7) * .15;
    c = lerp(c, float3(1, .84, .72), smoothstep(.52, .8, k) * saturate(d.y * 9));
  }
  float s = saturate(dot(d, _SunDir));
  c += float3(1, .65, .3) * (pow(s, 800) * 5 + pow(s, 40) * .5 + pow(s, 6) * .25);
  float a = atan2(d.x, d.z);
  float m1 = .085 + .035 * sin(a * 5) + .018 * sin(a * 13 + 1) + .006 * sin(a * 41) + .004 * sin(a * 97);
  float m2 = .04 + .022 * sin(a * 8 + 2) + .01 * sin(a * 19) + .004 * sin(a * 47);
  if (d.y < m1) c = lerp(c, float3(.45, .44, .6), .65);
  if (m1 > .1 && d.y > m1 - .018 && d.y < m1) c = lerp(c, float3(1, .88, .84), .6);
  if (d.y < m2) c = lerp(haze, float3(.34, .29, .42), saturate(d.y / m2 + .2) * .75);
  if (d.y < 0) c = haze;
  return c * _Day;
}
#endif
