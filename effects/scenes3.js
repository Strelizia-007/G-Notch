// ================= PORTAL: a rocket brings the photo out of a hole in space =================
{
  const at = [.56, -.10], out = .42, drop = 2.02, gone = 2.95;   // the hole; when the rocket leaves it, lets go of the photo, and is out of sight
  const pts = [[.75, -.02], [.56, -.10], [.24, -.29], [-.30, -.27], [-.60, -.02], [-.42, .27], [-.06, .24], [.02, .03], [.34, -.02], [.72, .28], [1.12, .74], [1.5, 1.2]];
  const path = t => { const k = t <= drop ? clamp((t - out) / (drop - out)) * 6 : 6 + Math.pow((t - drop) / (gone - drop), 1.35) * 3, i = Math.min(pts.length - 4, Math.floor(k)), f = Math.min(1, k - i), [a, b, c, d] = [0, 1, 2, 3].map(j => pts[i + j]); return [0, 1].map(j => .5 * (2 * b[j] + (c[j] - a[j]) * f + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * f * f + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * f * f * f)); };
  const way = t => { const a = path(t - .012), b = path(t + .012); return Math.atan2(b[1] - a[1], b[0] - a[0]); }, big = t => .25 + .75 * ease((t - out) / .35);
  const engine = t => { const p = path(t), a = way(t), s = .118 * big(t); return [p[0] - Math.cos(a) * s, p[1] - Math.sin(a) * s, a]; };

  const bg = full(`uniform float K, G; uniform vec2 At; void main(){ float a=.62*Env; vec3 c=vec3(.018,.008,.070)*a; float d=length(q-At); for(int i=0;i<3;i++){ float R=(.62-.13*float(i))*G*(1.+.03*sin(T*4.+float(i)*2.)), al=S(R,R-.004,d)*.16*Env; c=mix(c,vec3(.42,.08,.95),al); a+=(1.-a)*al; }
   vec2 p=rot(.35)*(q-vec2(-.50,.27)); float w=1.4/Res.y, R=.062, r=length(p), sh=length(p-vec2(-.020,.022)); vec3 k=mix(vec3(1.,.42,.13),vec3(.66,.12,.25),S(R*.98,R*.98+w,sh)); k=mix(k,vec3(1.,.66,.28),S(w,-w,abs(p.y-.018+.004*sin(p.x*60.))-.006)); k=mix(k,vec3(1.,.66,.28),S(w,-w,abs(p.y+.016)-.004)); k=mix(k,vec3(.03,.01,.07),S(R-.006-w,R-.006,r)); float pa=S(R+w,R,r); 
   vec2 e=p*vec2(1.,3.4); float er=length(e), ring=max(abs(er-.105)-.014,-9.); float behind=step(0.,p.y)*pa; float ra=S(w*3.,0.,ring-.007)*(1.-behind); vec3 rc=mix(vec3(1.,.83,.42),vec3(.03,.01,.07),S(-w*2.,w*2.,ring)); float on=Env*K; c=mix(c,k,pa*on); a=mix(a,1.,pa*on); c=mix(c,rc,ra*on); a=mix(a,1.,ra*on); o=vec4(c,a); }`);
  const twinkle = stars(`float a=h1(id)*6.283, d=.15+.95*h1(id+.4); p=vec2(cos(a)*d*1.1,sin(a)*d*.62); float tw=.5+.5*sin(t*(3.+3.*h1(id+.7))+id*2.4); col=h1(id+.2)<.35?vec3(1.,.78,.25):vec3(.80,.86,1.); w=(.008+.016*pow(h1(id+.6),3.))*tw*Env; return true;`);
  // the hole: paint stirred round and round, darker towards the middle
  const hole = full(`uniform vec2 At; uniform float K; void main(){ vec2 p=(q-At)*vec2(1.30,1.); float r=length(p), an=atan(p.y,p.x), R=.30*K; if(r>R*1.25||K<=.01){ o=vec4(0); return; } float w=1.5/Res.y/R, x=r/R; x*=1.+.035*sin(an*5.+T*4.)+.022*sin(an*9.-T*6.);
   float sw=an+log(max(x,.02))*3.4+T*5.2, arm=.5+.5*sin(sw*2.); vec3 c=vec3(.24,.04,.62); c=mix(c,vec3(.55,.07,.88),S(.92,.92-w,x+arm*.10)); c=mix(c,vec3(.98,.10,.52),S(.76,.76-w,x+arm*.13)); c=mix(c,vec3(1.,.38,.12),S(.61,.61-w,x+arm*.13)); c=mix(c,vec3(1.,.74,.20),S(.48,.48-w,x+arm*.11)); c=mix(c,vec3(1.,.96,.80),S(.38,.38-w,x+arm*.09)); c=mix(c,vec3(.022,.008,.085),S(.29,.29-w,x+arm*.05));
   float line=S(.030,.012,abs(fract(sw/3.1416+.25)-.5)*x)*S(.34,.42,x)*S(.97,.9,x); c=mix(c,c*1.25+.06,line*.8); c=mix(c,vec3(.020,.008,.050),S(.955-w,.955,x)); o=vec4(c,1.)*S(1.,1.-w,x); }`);
  // smoke: round puffs that leave the engine, slow down, swell and shrink away. First all the ink, then all the paint, so they melt into one cloud
  const N = 72, puff = prog(LIB + `uniform vec4 P[${N}]; uniform float H[${N}]; uniform float Ink; out vec2 l; out float heat; void main(){ vec4 p=P[gl_InstanceID]; heat=H[gl_InstanceID]; l=vec2(float(gl_VertexID&1),float(gl_VertexID>>1))*2.-1.; gl_Position=p.z<=0.?vec4(2,2,2,1):vec4((p.xy+l*(p.z+Ink)+Shake)*2./vec2(As,1.),0,1); }`,
    LIB + `uniform float Ink; in vec2 l; in float heat; out vec4 o; void main(){ float r=length(l), w=fwidth(r)*1.2; if(r>1.){ o=vec4(0); return; } vec3 a=vec3(.44,.33,.72), b=vec3(.80,.74,.98), c=vec3(1.); if(heat>.72){ a=vec3(1.,.42,.05); b=vec3(1.,.74,.14); c=vec3(1.,.95,.62); } else if(heat>.45){ a=vec3(.93,.20,.16); b=vec3(1.,.47,.13); c=vec3(1.,.76,.34); } float s=length(l-vec2(-.30,.36)); vec3 k=mix(b,a,S(1.02-w,1.02+w,s)); k=mix(k,c,S(.60+w,.60-w,s)); o=vec4(Ink>0.?vec3(.030,.012,.070):k,1.)*S(1.,1.-w,r)*Env; }`);
  const smoke = t => { const P = new Float32Array(N * 4), H = new Float32Array(N); let n = 0; const step = .020, last = Math.floor((Math.min(t, gone) - out) / step);
    for (let i = Math.max(0, last - 62); i <= last && n < N; i++) { const born = out + i * step, a = t - born, life = .85 + .45 * rnd(i + .3); if (a < 0 || a > life) continue; const [x, y, d] = engine(born), push = .13 * (1 - Math.exp(-a * 5)), side = (rnd(i + .7) - .5) * (.022 + .10 * (1 - Math.exp(-a * 3))), z = big(born);
      P.set([x - Math.cos(d) * push - Math.sin(d) * side, y - Math.sin(d) * push + Math.cos(d) * side + .03 * a * a, (.013 + (.030 + .024 * rnd(i + .1)) * (1 - Math.exp(-a * 6))) * z * (1 - ease((a - life * .45) / (life * .55))), 0], n * 4); H[n++] = 1 - a * 5.2; }
    blend(OVER); for (const Ink of [.0050, 0]) { use(puff, { P, H, Ink }); gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, n); } };
  // the rocket points to the right in its own space; its flame starts at the engine
  const ship = prog(LIB + `uniform vec4 At; out vec2 l; void main(){ l=(vec2(float(gl_VertexID&1),float(gl_VertexID>>1))*2.-1.)*vec2(2.2,1.); gl_Position=vec4((At.xy+rot(-At.w)*l*At.z+Shake)*2./vec2(As,1.),0,1); }`,
    LIB + `uniform vec4 At; uniform float Up; in vec2 l; out vec4 o; float tri_(vec2 p,vec2 a,vec2 b,vec2 c){ vec2 e0=b-a,e1=c-b,e2=a-c,v0=p-a,v1=p-b,v2=p-c; vec2 x=v0-e0*clamp(dot(v0,e0)/dot(e0,e0),0.,1.),y=v1-e1*clamp(dot(v1,e1)/dot(e1,e1),0.,1.),z=v2-e2*clamp(dot(v2,e2)/dot(e2,e2),0.,1.); float s=sign(e0.x*e2.y-e0.y*e2.x); vec2 d=min(min(vec2(dot(x,x),s*(v0.x*e0.y-v0.y*e0.x)),vec2(dot(y,y),s*(v1.x*e1.y-v1.y*e1.x))),vec2(dot(z,z),s*(v2.x*e2.y-v2.y*e2.x))); return -sqrt(d.x)*sign(d.y); }
    void lay(inout vec3 c,inout float a,float d,vec3 k,float w){ float ink=S(w,-w,d-.040), in_=S(w,-w,d); c=mix(c,vec3(.030,.012,.060),ink); a=max(a,ink); c=mix(c,k,in_); }
    void main(){ vec2 p=l; p.y*=Up; float w=1.3/Res.y/At.z; vec3 c=vec3(0); float a=0.;
     float fx=-(p.x+.98), fl=.95+.16*sin(T*47.)+.10*sin(T*83.); if(fx>0.){ float k=fx/fl, wob=.05*sin(fx*16.-T*60.)*k, h=.27*sqrt(max(0.,1.-k))*(1.-.25*k)+.05*S(.0,.2,k)*(1.-k); float d=abs(p.y+wob)-h; if(k<1.){ lay(c,a,d,vec3(.98,.20,.06),w); c=mix(c,vec3(1.,.56,.06),S(w,-w,d+.075+.10*k)); c=mix(c,vec3(1.,.93,.55),S(w,-w,d+.145+.17*k)); } }
     vec2 m=vec2(p.x,abs(p.y)); float body=max(length(vec2(p.x+.05,m.y+.92))-1.30,-1.02-p.x+.10);
     vec3 red=p.y>0.?vec3(1.,.13,.20):vec3(.70,.04,.17); lay(c,a,tri_(m,vec2(-.30,.28),vec2(-1.12,.74),vec2(-.80,.16))-.03,red,w);
     lay(c,a,max(abs(p.x+.98)-.09,m.y-.23),p.y>.04?vec3(.42,.44,.60):vec3(.24,.24,.40),w);
     vec3 sk=mix(vec3(.62,.66,.90),vec3(1.),S(-.15-w,-.15+w,p.y+.05*p.x)); sk=mix(sk,red,S(.52-w,.52+w,p.x+.10*(1.-m.y*m.y*4.))); sk=mix(sk,vec3(1.,.70,.10),S(w,-w,abs(p.x+.62)-.05)); sk=mix(sk,vec3(.030,.012,.060),S(w,-w,abs(p.x-.52+.10*(1.-m.y*m.y*4.))-.013)); lay(c,a,body,sk,w);
     c=mix(c,vec3(1.),S(w,-w,length((p-vec2(.02,.245))*vec2(.16,1.))-.030)*step(p.x,.40)); float wn=length(p-vec2(.16,0.)); c=mix(c,vec3(.030,.012,.060),S(w,-w,wn-.225)); c=mix(c,vec3(1.,.70,.10),S(w,-w,wn-.190)); c=mix(c,vec3(.030,.012,.060),S(w,-w,wn-.145)); c=mix(c,p.y+p.x*.5>.10?vec3(.45,.88,1.):vec3(.08,.45,.92),S(w,-w,wn-.118)); c=mix(c,vec3(1.),S(w,-w,length(p-vec2(.11,.055))-.030));
     lay(c,a,length(max(abs(p-vec2(-.72,0.))-vec2(.30,.012),0.))-.035,red,w); o=vec4(c*a,a)*Env; }`);

  FX.Portal = { dur: 4.2, bloom: .22, shake: t => { const k = Math.exp(-Math.max(0, t - drop) * 9) * (t > drop) * .006; return [Math.sin(t * 90) * k, Math.cos(t * 77) * k]; }, draw(t, env) {
    const k = spring(t - .05, 9, 5) * (1 - ease((t - 1.75) / .4)); blend(OVER); use(bg, { K: clamp(t / .5), G: clamp(t / .5) * (1 - ease((t - 1.9) / .5)), At: at }); tri(); drawStars(twinkle, 60); use(hole, { At: at, K: Math.max(0, k) }); tri();
    rush(at[0], at[1], .16, clamp((t - out) / .4), [1, .92, .6]);
    const u = t - drop, p = path(t), a = way(t), s = .118 * big(t);
    if (t > out && t < gone + 1.1) smoke(t);
    const flying = t > out && t < gone, sit = [p[0] - Math.sin(a) * 0, p[1]];
    const up = Math.cos(a) < 0 ? -1 : 1;   // never upside down
    const c = u < 0 ? { x: sit[0] - Math.sin(a) * up * s * .95, y: sit[1] + Math.cos(a) * up * s * .95, s: .135 * big(t), rz: a + (up < 0 ? Math.PI : 0) + .05 * Math.sin(t * 20), a: t > out ? 1 : 0 }
      : (() => { const g = spring(u, 8, 5), e = ease(u / .45), p0 = path(drop), a0 = way(drop), u0 = Math.cos(a0) < 0 ? -1 : 1; return { x: mix(p0[0] - Math.sin(a0) * u0 * .112, 0, e), y: mix(p0[1] + Math.cos(a0) * u0 * .112, .015, e) + .008 * Math.sin(t * 2.4), s: mix(.135, .40, g), rz: (1 - e) * (a0 + (u0 < 0 ? Math.PI : 0)) + .05 * Math.sin(u * 7) * Math.exp(-u * 2.5), ry: (1 - ease(u / .7)) * 6.28, a: 1 }; })();
    if (u < 0) card(c);
    if (flying) { blend(OVER); use(ship, { At: [p[0], p[1], s, a], Up: up }); gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4); }
    if (u >= 0) { rush(0, .02, .30, clamp(u / .42)); card(toNotch(c, t, 3.4)); }
  } };
}
