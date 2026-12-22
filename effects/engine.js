// Phone-sharing effects: one WebGL2 canvas, see-through where nothing is drawn, so it can lie over the desktop.
// Every scene is linear-light and HDR, then gets a glow pass and one soft tone curve.
'use strict';
const cv = document.getElementById('fx'), gl = cv.getContext('webgl2', { alpha: true, premultipliedAlpha: true, antialias: false, powerPreference: 'high-performance', preserveDrawingBuffer: true });
gl.getExtension('EXT_color_buffer_float'); gl.getExtension('OES_texture_float_linear');
let W = 1, H = 1, A = 1.78, shake = [0, 0];
const clamp = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x)), mix = (a, b, k) => a + (b - a) * k, ease = x => { x = clamp(x); return x * x * (3 - 2 * x); }, out = (x, n = 3) => 1 - Math.pow(1 - clamp(x), n);
const spring = (t, f = 7, d = 5) => t <= 0 ? 0 : 1 - Math.exp(-d * t) * Math.cos(f * t), rnd = n => { const x = Math.sin(n * 127.1 + 3.7) * 43758.5453; return x - Math.floor(x); };

const LIB = `#version 300 es
precision highp float; precision highp sampler3D;
float S(float a,float b,float x){ x=clamp((x-a)/(b-a),0.,1.); return x*x*(3.-2.*x); }
uniform float T, As, Env; uniform vec2 Res, Shake; uniform sampler3D N;
float h1(float n){ return fract(sin(n*127.1+3.7)*43758.5453); }
vec4 nz(vec3 p){ return textureLod(N, p, 0.); }
// a clean step, and flat colours: how hot something is -> one of five paints
float st(float a,float x){ float w=max(fwidth_(x),.02); return S(a-w,a+w,x); }
vec3 fire(float x){ vec3 c=vec3(.23,.015,.075); c=mix(c,vec3(.72,.035,.055),S(.18,.22,x)); c=mix(c,vec3(1.,.19,.02),S(.40,.44,x)); c=mix(c,vec3(1.,.50,.03),S(.70,.74,x)); return mix(c,vec3(1.,.90,.42),S(1.10,1.14,x)); }
vec3 paint(float s,vec3 a,vec3 b,vec3 c){ return mix(mix(a,b,S(.36,.40,s)),c,S(.64,.68,s)); }
mat2 rot(float a){ float c=cos(a), s=sin(a); return mat2(c,-s,s,c); }
`;
const VS = LIB.replace(/fwidth_\(x\)/, "0.") + `out vec2 q; void main(){ vec2 p=vec2(gl_VertexID==1?3.:-1., gl_VertexID==2?3.:-1.); q=p*.5*vec2(As,1.)-Shake; gl_Position=vec4(p,0,1); }`;
const FS = LIB.replace('fwidth_', 'fwidth') + 'in vec2 q; out vec4 o;\n';
// a program is made when it is first used: the page opens at once, and an effect only costs its own
function prog(vs, fs) { let made; const get = () => made || (made = build(vs, fs)); return { get p() { return get().p; }, get u() { return get().u; } }; }
function build(vs, fs) { vs = vs.replace('fwidth_(x)', '0.'); fs = fs.replace('fwidth_', 'fwidth');
  const p = gl.createProgram();
  for (const [k, s] of [[gl.VERTEX_SHADER, vs], [gl.FRAGMENT_SHADER, fs]]) { const h = gl.createShader(k); gl.shaderSource(h, s); gl.compileShader(h); if (!gl.getShaderParameter(h, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(h) + '\n' + s.split('\n').map((l, i) => i + 1 + ' ' + l).filter((l, i) => gl.getShaderInfoLog(h).includes(':' + (i + 1) + ':')).join('\n')); gl.attachShader(p, h); }
  gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p));
  const u = {}; for (let i = 0; i < gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i++) { const a = gl.getActiveUniform(p, i), n = a.name.replace('[0]', ''); u[n] = { at: gl.getUniformLocation(p, n), type: a.type }; }
  return { p, u };
}
const full = fs => prog(VS, FS + fs);
const none = gl.createVertexArray();
let common = {};
function use(P, uni) {
  gl.useProgram(P.p); gl.bindVertexArray(none); let unit = 0; const all = { ...common, ...uni };
  for (const k in P.u) {
    const { at, type } = P.u[k], v = all[k]; if (v === undefined) throw new Error('no value for ' + k);
    if (type === gl.SAMPLER_2D || type === gl.SAMPLER_3D) { gl.activeTexture(gl.TEXTURE0 + unit); gl.bindTexture(type === gl.SAMPLER_3D ? gl.TEXTURE_3D : gl.TEXTURE_2D, v.tex || v); gl.uniform1i(at, unit++); }
    else if (type === gl.FLOAT) typeof v === 'number' ? gl.uniform1f(at, v) : gl.uniform1fv(at, v); else if (type === gl.FLOAT_VEC2) gl.uniform2fv(at, v); else if (type === gl.FLOAT_VEC3) gl.uniform3fv(at, v); else if (type === gl.FLOAT_VEC4) gl.uniform4fv(at, v); else if (type === gl.INT) gl.uniform1i(at, v);
  }
}
const OVER = [gl.ONE, gl.ONE_MINUS_SRC_ALPHA], ADD = [gl.ONE, gl.ONE];
function blend(b) { if (b) { gl.enable(gl.BLEND); gl.blendFunc(...b); } else gl.disable(gl.BLEND); }
function to(t) { gl.bindFramebuffer(gl.FRAMEBUFFER, t ? t.fb : null); gl.viewport(0, 0, t ? t.w : W, t ? t.h : H); }
function target(w, h) {
  const t = { w: Math.max(2, w | 0), h: Math.max(2, h | 0), tex: gl.createTexture(), fb: gl.createFramebuffer() };
  gl.bindTexture(gl.TEXTURE_2D, t.tex); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA16F, t.w, t.h, 0, gl.RGBA, gl.HALF_FLOAT, null);
  for (const [k, v] of [[gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, k, v);
  gl.bindFramebuffer(gl.FRAMEBUFFER, t.fb); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t.tex, 0); return t;
}
const tri = () => gl.drawArrays(gl.TRIANGLES, 0, 3);

// ---- noise that repeats: red = big round puffs, green = small puffs, blue = soft field, alpha = ridges ----
const noise = (() => {
  const n = 72, d = new Float32Array(n * n * n * 4), tables = {};
  const lat = (f, seed) => tables[f + '.' + seed] || (tables[f + '.' + seed] = Float32Array.from({ length: f * f * f }, (_, i) => rnd(i * 1.37 + seed * 91.7)));
  const val = (x, y, z, f, seed) => { const L = lat(f, seed); x *= f; y *= f; z *= f; const i = x | 0, j = y | 0, k = z | 0; let a = x - i, b = y - j, c = z - k; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); c = c * c * (3 - 2 * c); const I = (i + 1) % f, J = ((j + 1) % f) * f, K = ((k + 1) % f) * f * f, i0 = i % f, j0 = (j % f) * f, k0 = (k % f) * f * f;
    return mix(mix(mix(L[i0 + j0 + k0], L[I + j0 + k0], a), mix(L[i0 + J + k0], L[I + J + k0], a), b), mix(mix(L[i0 + j0 + K], L[I + j0 + K], a), mix(L[i0 + J + K], L[I + J + K], a), b), c); };
  // balls packed in space: how near the closest one is
  const puffs = (f, seed) => { const px = new Float32Array(f * f * f * 3); for (let i = 0; i < px.length; i++) px[i] = .15 + .7 * rnd(i * 2.13 + seed * 17.3); const r = new Float32Array(n * n * n); let o = 0;
    for (let z = 0; z < n; z++) for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const X = x / n * f, Y = y / n * f, Z = z / n * f, i = X | 0, j = Y | 0, k = Z | 0; let m = 9; for (let c = -1; c < 2; c++) for (let b = -1; b < 2; b++) for (let a = -1; a < 2; a++) { const q = (((k + c + f) % f) * f * f + ((j + b + f) % f) * f + (i + a + f) % f) * 3, dx = i + a + px[q] - X, dy = j + b + px[q + 1] - Y, dz = k + c + px[q + 2] - Z, l = dx * dx + dy * dy + dz * dz; if (l < m) m = l; } r[o++] = clamp(1.08 - Math.sqrt(m) * 1.02); } return r; };
  const A4 = puffs(4, 1), A8 = puffs(8, 2);
  for (let z = 0, o = 0, i = 0; z < n; z++) for (let y = 0; y < n; y++) for (let x = 0; x < n; x++, o += 4, i++) { const X = x / n, Y = y / n, Z = z / n, a = val(X, Y, Z, 4, 1), b = val(X, Y, Z, 8, 2); d[o] = A4[i] * .82 + A8[i] * .18; d[o + 1] = A8[i]; d[o + 2] = clamp((val(X, Y, Z, 4, 5) * .7 + val(X, Y, Z, 8, 6) * .3 - .5) * 1.5 + .5); d[o + 3] = 1 - Math.abs(2 * (a * .7 + b * .3) - 1); }
  const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_3D, t); gl.texImage3D(gl.TEXTURE_3D, 0, gl.RGBA16F, n, n, n, 0, gl.RGBA, gl.FLOAT, d);
  gl.texParameteri(gl.TEXTURE_3D, gl.TEXTURE_MIN_FILTER, gl.LINEAR); gl.texParameteri(gl.TEXTURE_3D, gl.TEXTURE_MAG_FILTER, gl.LINEAR); return t;
})();

// ---- the photo ----
const photo = { tex: gl.createTexture(), k: 1.5 };
function setPhoto(img) {
  const k = clamp(img.width / img.height, .62, 1.6), c = document.createElement('canvas'); c.width = k > 1 ? 1024 : 1024 * k; c.height = c.width / k; const s = Math.max(c.width / img.width, c.height / img.height);
  c.getContext('2d').drawImage(img, (c.width - img.width * s) / 2, (c.height - img.height * s) / 2, img.width * s, img.height * s); photo.k = k;
  gl.bindTexture(gl.TEXTURE_2D, photo.tex); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true); gl.texImage2D(gl.TEXTURE_2D, 0, gl.SRGB8_ALPHA8, gl.RGBA, gl.UNSIGNED_BYTE, c); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, false); gl.generateMipmap(gl.TEXTURE_2D);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
}
// x, y: centre (screen height = 1, middle = 0,0); s: height; rx, ry, rz: turns; rim: light on the edge; heat: glowing hot
const cardP = prog(LIB + `uniform vec4 At; uniform vec3 Turn; uniform vec2 Size; out vec2 l; out vec3 nrm;
void main(){ vec2 c=vec2(float(gl_VertexID&1), float(gl_VertexID>>1))*2.-1.; l=c*(Size*.5+.12*At.z); vec3 p=vec3(l,0), n=vec3(0,0,1);
 p.yz=rot(Turn.x)*p.yz; n.yz=rot(Turn.x)*n.yz; p.xz=rot(Turn.y)*p.xz; n.xz=rot(Turn.y)*n.xz; p.xy=rot(Turn.z)*p.xy; n.xy=rot(Turn.z)*n.xy; nrm=n;
 float w=(2.4-p.z)/2.4; gl_Position=vec4((At.xy+Shake)*2./vec2(As,1.)*w+p.xy*2./vec2(As,1.), 0, w); }`,
 LIB + `in vec2 l; in vec3 nrm; out vec4 o; uniform vec2 Size; uniform vec4 At, Rim; uniform float Heat, Lit; uniform sampler2D Pic;
float box(vec2 p,vec2 b,float r){ vec2 d=abs(p)-b+r; return length(max(d,0.))+min(max(d.x,d.y),0.)-r; }
void main(){ float s=At.z, sd=box(l,Size*.5+.030*s,.075*s), in_=box(l,Size*.5,.050*s), px=fwidth(sd), a=S(px,-px,sd-.011*s);
 vec3 n=normalize(nrm); if(n.z<0.) n=-n; vec2 uv=l/Size+.5; vec3 c=texture(Pic,uv).rgb*Lit; float t=dot(l/s,normalize(vec2(1,.55)))-n.x*3.4+.1; c+=.16*(S(-.012,.0,.055-abs(t))+S(-.012,.0,.014-abs(t-.10)));
 vec3 fr=mix(vec3(1.),Rim.rgb,min(Rim.a*.75,.85)); if(dot(n,normalize(vec3(-.3,.5,.9)))<.80) { fr*=.80; c*=.86; } c=mix(c,fr,S(-px,px,in_));
 float hn=nz(vec3(uv*.9,T*.35)).r+.35*S(-.10*s,0.,sd); float hot=clamp(Heat,0.,1.)*1.5; c=mix(c,fire(.12+hn*hot*1.05),S(.38,.42,hn*hot));
 c=mix(c,vec3(.020,.010,.045),S(-px,px,sd)); float sh=.34*S(px,-px,box(l-vec2(.030,-.042)*s,Size*.5+.034*s,.078*s)); o=vec4(c*a, max(a,sh))*At.w; }`);
function card(c) {
  if (c.a <= 0 || c.s <= .004) return; const k = photo.k, h = k > 1 ? c.s / Math.sqrt(k) : c.s, w = h * k;
  blend(OVER); use(cardP, { At: [c.x, c.y, c.s, clamp(c.a ?? 1)], Turn: [c.rx || 0, c.ry || 0, c.rz || 0], Size: [w * (c.sx || 1), h * (c.sy || 1)], Rim: c.rim || [0, 0, 0, 0], Heat: c.heat || 0, Lit: c.lit ?? 1, Pic: photo }); gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
}
// Germu sits on the photo's top edge: her picture with an ink line around it, then her two paws over the edge
const germu = []; let germuPaint = null;
function setGermu(pics) {
  germuPaint = germuPaint || { sit: prog(LIB + `uniform vec4 At; uniform vec2 Turn; out vec2 u; void main(){ vec2 l=vec2(float(gl_VertexID&1),float(gl_VertexID>>1))*vec2(1.16,1.12)-vec2(.58,.04); u=vec2(l.x+.5,l.y); l*=vec2(At.z,At.z*.825*Turn.y); gl_Position=vec4((At.xy+rot(-Turn.x)*l+Shake)*2./vec2(As,1.),0,1); }`,
    LIB + `in vec2 u; out vec4 o; uniform sampler2D Pic; uniform float Op; float al(vec2 p){ return texture(Pic,p).a*step(0.,p.x)*step(p.x,1.)*step(0.,p.y)*step(p.y,1.); } void main(){ vec4 c=texture(Pic,u); float a=al(u), k=a; for(int i=0;i<16;i++){ float w=float(i)*.3927; k=max(k,al(u+vec2(cos(w),sin(w)*1.21)*.020)); } o=vec4(mix(vec3(.020,.010,.045),c.rgb,a)*k,k)*Op; }`),
    paw: prog(LIB + `uniform vec4 At; uniform vec2 Turn; out vec2 l; void main(){ l=vec2(float(gl_VertexID&1),float(gl_VertexID>>1))*2.-1.; gl_Position=vec4((At.xy+rot(-Turn.x)*(l*At.z*vec2(1.,.74))+Shake)*2./vec2(As,1.),0,1); }`,
    LIB + `in vec2 l; out vec4 o; uniform float Op; void main(){ float r=length(l), w=fwidth(r)*1.3; vec3 c=mix(vec3(.90,.66,.42),vec3(.76,.46,.25),S(-.30,-.36,l.y)); float t=min(abs(l.x-.27),abs(l.x+.27)); c=mix(c,vec3(.020,.010,.045),S(.07+w,.07,t)*S(-.12,-.16,l.y)); c=mix(c,vec3(.020,.010,.045),S(.80-w,.80+w,r)); o=vec4(c,1.)*S(1.,1.-w,r)*Op; }`) };
  for (const p of pics) { const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true); gl.texImage2D(gl.TEXTURE_2D, 0, gl.SRGB8_ALPHA8, gl.RGBA, gl.UNSIGNED_BYTE, p); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, false); gl.generateMipmap(gl.TEXTURE_2D);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE); germu.push(t); }
}
function rider(c, t, part) {
  if (!germu.length || c.s <= .004) return; const k = photo.k, h = (k > 1 ? c.s / Math.sqrt(k) : c.s) * (c.sy || 1) / 2 + .030 * c.s, w = (k > 1 ? c.s * Math.sqrt(k) : c.s * k) * (c.sx || 1), rz = c.rz || 0, g = Math.min(.60 * c.s, w * .8), at = (x, y) => [c.x + Math.cos(rz) * x - Math.sin(rz) * y, c.y + Math.sin(rz) * x + Math.cos(rz) * y];
  blend(OVER); if (part === 0) { const [x, y] = at(0, h - g * .10); use(germuPaint.sit, { At: [x, y, g, 0], Turn: [rz + .07 * Math.sin(t * 3.1), 1 + .035 * Math.sin(t * 6.2)], Pic: germu[Math.floor(t / .9) % germu.length], Op: c.a ?? 1 }); gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4); return; }
  for (const s of [-1, 1]) { const [x, y] = at(s * g * .30, h + g * .015 * Math.sin(t * 6.2 + s)); use(germuPaint.paw, { At: [x, y, g * .125, 0], Turn: [rz, 0], Op: c.a ?? 1 }); gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4); }
}
// the last move of every scene: the photo is pulled into the notch
const NOTCH = .468;
function toNotch(c, t, at, dur = .42) { const k = clamp((t - at) / dur); if (k <= 0) return c; const e = k * k * (2.7 * k - 1.7), m = ease(k); return { ...c, x: mix(c.x, 0, m), y: mix(c.y, NOTCH, e), s: mix(c.s, .03, Math.pow(k, 2.2)), rz: (c.rz || 0) * (1 - m), ry: (c.ry || 0) * (1 - m), rx: mix(c.rx || 0, -.5, m) * (k < 1), sy: 1 + .45 * Math.sin(k * k * 3.14), sx: 1 - .3 * Math.sin(k * k * 3.14), a: (c.a ?? 1) * (1 - clamp((k - .9) / .1)) }; }

// ---- light streaks: a scene says where spark `id` is at time t; each is drawn as a short chain of glowing lines ----
const sparks = (body, extra = '') => prog(LIB + extra + `uniform float Seg, Dt; out vec3 c; out vec3 e;
bool at(float id, float t, out vec2 p, out vec3 col, out float w){ ${body} }
void main(){ float k=mod(float(gl_InstanceID),Seg), id=floor(float(gl_InstanceID)/Seg); vec2 p,r; vec3 c2; float w,w2; c=vec3(0); e=vec3(0); gl_Position=vec4(2,2,2,1);
 if(!at(id,T-k*Dt,p,c,w)||!at(id,T-(k+1.)*Dt,r,c2,w2)) return; float f0=1.-k/Seg, f1=1.-(k+1.)/Seg; if(k>0.){ vec2 pp; float ww; at(id,T,pp,c,ww); w=ww; w2=ww; }
 vec2 d=p-r; float L=length(d); d=L>1e-5?d/L:vec2(0,1); vec2 s=vec2(float(gl_VertexID&1)*2.-1., float(gl_VertexID>>1)); float cap=k<.5?w:.0015; float ww=mix(w*f1,w*f0,s.y); e=vec3(s.x, k<.5&&s.y>.5?1.:0., k<.5?L/max(L+w,1e-5):2.); if(k<.5) e.y=s.y;
 vec2 x=mix(r,p+d*cap,s.y)+vec2(-d.y,d.x)*s.x*max(ww,.6/Res.y); gl_Position=vec4((x+Shake)*2./vec2(As,1.),0,1); }`,
 LIB + `in vec3 c; in vec3 e; out vec4 o; void main(){ float y=e.z<1.?max(0.,(e.y-e.z)/max(1.-e.z,1e-4)):0., r=length(vec2(e.x,y)), w=max(fwidth(e.x),.02); o=vec4(c,1.)*S(1.,1.-w*1.5,r); }`);
// four-pointed twinkles
const stars = (body, extra = '') => prog(LIB + extra + `out vec3 c; out vec2 l; bool at(float id, float t, out vec2 p, out vec3 col, out float w){ ${body} }
void main(){ float id=float(gl_InstanceID), w; vec2 p; l=vec2(float(gl_VertexID&1),float(gl_VertexID>>1))*2.-1.; c=vec3(0); gl_Position=vec4(2,2,2,1); if(!at(id,T,p,c,w)) return; gl_Position=vec4((p+rot(T*1.5+id)*l*w+Shake)*2./vec2(As,1.),0,1); }`,
 LIB + `in vec3 c; in vec2 l; out vec4 o; void main(){ vec2 a=sqrt(abs(l)); float r=a.x+a.y, w=max(fwidth(r),.03); o=vec4(mix(c,vec3(1.),S(.62,.55,r)),1.)*S(1.,1.-w,r); }`);
function drawStars(P, count, uni) { blend(OVER); use(P, uni || {}); gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, count); }
// lines rushing out from a hit
const rushP = full(`uniform vec3 At; uniform float K; uniform vec3 Col; void main(){ vec2 d=q-At.xy; float a=atan(d.y,d.x)*11.459, i=floor(a), f=abs(fract(a)-.5), h=h1(i+3.), r=length(d); float r0=At.z*(.75+.5*h)+K*.55, on=step(.35,h); float w=.42*S(r0,r0+.55,r)*(1.-K)*(.5+h*.5); o=vec4(Col,1.)*S(w,w-fwidth(a)*1.2,f)*on*step(r0,r)*.92; if(K>=1.) o=vec4(0); }`);
const burstP = full(`uniform vec3 At; uniform float K; uniform vec3 Col, Col2; void main(){ vec2 d=q-At.xy; float a=atan(d.y,d.x)+.2, r=length(d)/At.z, sp=a*1.7507, z=.42+.58*pow(1.-abs(fract(sp)*2.-1.),1.15)*(.62+.38*h1(floor(sp)+5.)), k=1.-pow(1.-K,4.), hole=S(.35,1.,K)*1.15; float R=r/(z*k); float w=fwidth(R); o=vec4(mix(Col,Col2,S(.60-w,.60+w,R)),1.)*S(1.,1.-w*1.5,R)*S(hole-w,hole+w,R); if(K<=0.||K>=1.) o=vec4(0); }`);
function rush(x, y, r, k, col = [1, 1, 1]) { if (k <= 0 || k >= 1) return; blend(OVER); use(rushP, { At: [x, y, r], K: k, Col: col }); tri(); }
function burst(x, y, r, k, a = [1, .98, .86], b = [1, .66, .08]) { if (k <= 0 || k >= 1) return; blend(OVER); use(burstP, { At: [x, y, r], K: k, Col: a, Col2: b }); tri(); }
function drawSparks(P, count, uni, seg = 6, dt = .012) { blend(OVER); use(P, { ...uni, Seg: seg, Dt: dt }); gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, count * seg); }

// ---- smoke, fire, cloud: a ray through real 3D density. The scene gives float dens(vec3 p) and void light(vec3 p, float d, out vec3 glow, out vec3 lit) ----
const volume = (body, steps = 26) => full(`uniform vec2 Z; vec3 wq;   // wq: where in the puffs we are; a ball is bright on the side that faces the light
float ball(){ return (nz(wq).r-nz(wq+vec3(-.045,.075,.05)).r)*3.1+(nz(wq).r-.62)*.55; }
${body}
void main(){ vec3 ro=vec3(0,0,3.2), rd=normalize(vec3(q,-3.2)); float st_=(Z.y-Z.x)/float(${steps}); vec2 c=vec2(0); float a=0., zz=0.;
 for(int i=0;i<${steps};i++){ float z=Z.y-(float(i)+.5)*st_; vec3 p=ro+rd*((3.2-z)/-rd.z); float d=dens(p); if(d>.004){ float s,h; light(p,d,s,h); float k=1.-exp(-d*st_*46.); c+=(1.-a)*k*vec2(s,h); a+=(1.-a)*k; if(a>.985) break; } } o=vec4(c,0.,a); }`);
let S0, V0, chain = [], VS_ = .5;
function detail(k) { if (k === VS_) return; VS_ = k; if (V0) { gl.deleteTexture(V0.tex); gl.deleteFramebuffer(V0.fb); V0 = target(W * k, H * k); } }
const paintP = full(`uniform sampler2D Src; uniform vec3 Pa, Pb, Pc, Ink; uniform float Op, Cut; void main(){ vec2 u=gl_FragCoord.xy/Res, e=.75/vec2(textureSize(Src,0)); vec4 s=(texture(Src,u+e)+texture(Src,u-e)+texture(Src,u+vec2(e.x,-e.y))+texture(Src,u+vec2(-e.x,e.y)))*.15+texture(Src,u)*.4;
 float th=mix(1.02,Cut,Env), w=max(fwidth(s.a),.01), a=S(th-w,th+w,s.a); if(a<=0.){ o=vec4(0); return; } vec2 v=s.rg/max(s.a,.05); float ws=max(fwidth(v.x),.01), wh=max(fwidth(v.y),.01);
 vec3 c=mix(mix(Pa,Pb,S(.38-ws,.38+ws,v.x)),Pc,S(.66-ws,.66+ws,v.x)); if(v.y>.10){ float h=v.y; vec3 f=mix(c,vec3(.72,.035,.055),S(.22-wh,.22+wh,h)); f=mix(f,vec3(1.,.19,.02),S(.42-wh,.42+wh,h)); f=mix(f,vec3(1.,.50,.03),S(.68-wh,.68+wh,h)); c=mix(f,vec3(1.,.90,.42),S(1.0-wh,1.0+wh,h)); }
 c=mix(mix(Ink,c,.35*step(.5,v.y)),c,S(th+.10,th+.10+w,s.a)); o=vec4(c,1.)*a*Op; }`);
// pal: shadow, middle, light, ink
function fog(P, uni, z, pal, op = 1, cut = .42) { to(V0); blend(null); use(P, { Z: z, ...uni }); tri(); to(S0); blend(OVER); use(paintP, { Src: V0, Pa: pal[0], Pb: pal[1], Pc: pal[2], Ink: pal[3], Op: op, Cut: cut }); tri(); }
const copyP = full(`uniform sampler2D Src; void main(){ vec2 u=gl_FragCoord.xy/Res, e=.5/vec2(textureSize(Src,0)); o=(texture(Src,u+e)+texture(Src,u-e)+texture(Src,u+vec2(e.x,-e.y))+texture(Src,u+vec2(-e.x,e.y)))*.25; }`);
const downP = full(`uniform sampler2D Src; uniform vec2 To; uniform float Cut; void main(){ vec2 u=gl_FragCoord.xy/To, e=1./vec2(textureSize(Src,0)); vec3 c=vec3(0); for(int i=0;i<4;i++){ vec2 s=vec2(i&1,i>>1)*2.-1.; c+=min(texture(Src,u+s*e).rgb,vec3(12)); } c*=.25; float l=max(c.r,max(c.g,c.b)); o=vec4(c*(Cut>0.?S(Cut*.6,Cut*1.6,l):1.),0); }`);
const upP = full(`uniform sampler2D Src; uniform vec2 To; uniform float K; void main(){ vec2 u=gl_FragCoord.xy/To, e=1./vec2(textureSize(Src,0)); vec3 c=texture(Src,u).rgb*4.; for(int i=0;i<4;i++){ vec2 s=vec2(i&1,i>>1)*2.-1.; c+=texture(Src,u+s*e).rgb*2.+texture(Src,u+vec2(s.x*float(i<2),s.x*float(i>1))*e*1.5).rgb; } o=vec4(c/16.*K,0); }`);
const lastP = full(`uniform sampler2D Src, Glow; uniform float Bloom; vec3 srgb(vec3 c){ return mix(12.92*c, 1.055*pow(max(c,.0031),vec3(1./2.4))-.055, step(.0031,c)); }
void main(){ vec2 u=gl_FragCoord.xy/Res; vec4 s=texture(Src,u); vec3 c=max(s.rgb,0.)+texture(Glow,u).rgb*Bloom; float m=max(c.r,max(c.g,c.b)); if(m>1.){ c/=m; m=1.; }
 float g=srgb(vec3(m)).x, a=max(s.a,g*step(s.a,m)); a=clamp(max(a,s.a),0.,1.); vec3 t=c/max(max(s.a,m),1e-4); o=vec4(srgb(min(t,1.))*a,a)+vec4(vec3((h1(dot(gl_FragCoord.xy,vec2(.071,.113)))-.5)/255.),0.)*step(.004,a); }`);

function size(w, h) {
  if (w === W && h === H && S0) return; W = cv.width = w; H = cv.height = h; A = W / H;
  for (const t of [S0, V0, ...chain]) if (t) { gl.deleteTexture(t.tex); gl.deleteFramebuffer(t.fb); }
  S0 = target(W, H); V0 = target(W * VS_, H * VS_); chain = []; for (let i = 1; i <= 6; i++) chain.push(target(W >> i, H >> i));
}
const FX = {};   // name -> { dur, bloom, init(), step(t, dt), draw(t) }
function frame(fx, t) {
  const env = clamp(t / .18) * (1 - ease((t - fx.dur + .4) / .4)); shake = fx.shake ? fx.shake(t) : [0, 0]; common = { T: t, As: A, Env: env, Res: [W, H], Shake: shake, N: noise };
  to(S0); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT); fx.draw(t, env);
  blend(null); chain.forEach((c, i) => { to(c); use(downP, { Src: i ? chain[i - 1] : S0, To: [c.w, c.h], Cut: i ? 0 : fx.cut || .9 }); tri(); });
  blend(ADD); for (let i = chain.length - 2; i >= 0; i--) { to(chain[i]); use(upP, { Src: chain[i + 1], To: [chain[i].w, chain[i].h], K: .85 }); tri(); }
  to(null); blend(null); use(lastP, { Src: S0, Glow: chain[0], Bloom: (fx.bloom || .5) * env }); tri();
}
// any moment can be shown on its own: scenes with physics are played up to it in fixed steps
let simAt = 0, simFx = null; const DT = 1 / 120;
function show(name, t) { const fx = FX[name]; if (fx.step) { if (simFx !== fx || t < simAt - .001) { fx.init(); simFx = fx; simAt = 0; } while (simAt + DT <= t) { simAt += DT; fx.step(simAt, DT); } } frame(fx, t); }
