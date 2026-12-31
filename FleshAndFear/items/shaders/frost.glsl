// Dead limbs on what someone wears (Show/FrostLook.cs). meitouCharacterValue holds a number a limb (left arm, right arm, left leg,
// right leg): 0 down to -1 of black, from its end up. bind: x towards the character's left, y up, a person about 18 high.
float hash(vec3 p)
{
    p = fract(p * 0.3183099 + vec3(0.71, 0.113, 0.419));
    p *= 17.0;
    return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise(vec3 p)
{
    vec3 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(hash(i), hash(i + vec3(1, 0, 0)), f.x), mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
        mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x), mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void hookSurface(inout vec3 albedo, inout float gloss, inout float metal, inout float alpha, vec2 uv, vec4 meshColour, vec3 bind)
{
    vec4 limbs = meitouCharacterValue;
    if (dot(abs(limbs), vec4(1.0)) < 0.004) return;

    float arm = smoothstep(1.9, 2.5, abs(bind.x)) * smoothstep(8.4, 9.2, bind.y);
    float leg = (1.0 - smoothstep(6.8, 8.4, bind.y)) * smoothstep(0.0, 0.3, abs(bind.x));
    float value = bind.x > 0.0 ? limbs.x * arm + limbs.z * leg : limbs.y * arm + limbs.w * leg;
    float grain = 0.6 * noise(bind * 2.2) + 0.4 * noise(bind * 9.0);
    // How far up its limb the point is, 0 at the hand or foot: the cover climbs from there.
    float up = mix(clamp(bind.y / 8.4, 0.0, 1.0), clamp((bind.y - 8.4) / 5.6, 0.0, 1.0), step(leg, arm));
    float grown = smoothstep(0.0, 0.22, abs(value) * 1.35 - up - 0.3 * (1.0 - grain));
    if (value < 0.0)
    {
        float cover = grown * clamp(0.65 + 0.5 * grain, 0.0, 1.0);
        albedo = mix(albedo, albedo * vec3(0.2, 0.14, 0.15), cover);
        gloss *= 1.0 - 0.5 * cover;
    }
}
