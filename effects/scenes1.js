'use strict';
// ================= FIREWORKS: aerial shells with real drag and gravity, glowing smoke =================
{
  // x, y, burst time, kind (0 two-colour peony, 1 gold willow, 2 ring, 3 strobe), size, hue
  const shells = [[0, .1, .72, 1, 1.25, 0], [-.52, .2, .98, 0, .85, 1], [.55, .16, 1.16, 0, .9, 2], [-.27, -.06, 1.42, 2, .7, 3], [.3, .3, 1.55, 3, .8, 4], [-.64, -.02, 1.78, 3, .7, 2], [.66, -.04, 1.9, 1, .8, 0], [.05, .3, 2.05, 0, .8, 3]];
  const sh = `uniform vec4 Sh[8]; uniform vec2 Sk[8];
  vec3 hue(float h){ return h<.5?vec3(1.,.52,.03):h<1.5?vec3(1.,.05,.20):h<2.5?vec3(.03,.38,1.):h<3.5?vec3(.46,.07,1.):vec3(.05,.86,.62); }`;
  const P = sparks(`const float per=260.; int s=int(id/per); float n=mod(id,per); vec4 b=Sh[s]; vec2 z=Sk[s]; float u=t-b.z;
   if(n<1.){ if(u>0.||u<-.62) return false; float k=1.+u/.62; p=vec2(b.x+(b.x>0.?-.06:.06)*(1.-k)+.004*sin(t*40.),mix(-.56,b.y,1.-(1.-k)*(1.-k))); col=vec3(1.,.80,.28); w=.0085*(1.-.4*k); return true; }
   if(u<=0.) return false; float a=h1(id)*6.2832, y=h1(id+.31)*2.-1.; vec3 d=vec3(sqrt(1.-y*y)*vec2(cos(a),sin(a)),y); int kind=int(b.w); float sp=1., dr=2.6, g=.22, life=1.5, jit=h1(id+.77);
   if(kind==1){ dr=1.9; g=.34; life=2.1; sp=.80+.3*jit; } else if(kind==2){ if(n>120.) return false; a=n/120.*6.2832; d=vec3(cos(a),sin(a)*.42,sin(a)*.9); d.xy=rot(.5)*d.xy; life=1.3; } else if(kind==3){ sp=.6+.5*jit; life=1.6; } else { bool in_=n>170.; sp=in_?.5:.96+.09*jit; life=in_?1.2:1.5; }
   life*=.75+.4*jit; if(u>life) return false; float e=(1.-exp(-dr*u))/dr; p=b.xy+d.xy*e*sp*z.x*1.05; p.y-=g*(u/dr-e/dr)*1.7; float f=u/life;
   vec3 h=hue(z.y); if(kind==0&&n>170.) h=vec3(1.,.8,.45); if(kind==0) h=f>.62?mix(h,vec3(1.),.45):h;
   col=u<.09?vec3(1.,.96,.80):f<.45?h:mix(h,vec3(1.),h1(id+.6)<.35?.75:.12); w=(kind==1?.0060:.0084)*pow(1.-f,.55)*(.75+.5*jit)*(.80+.25*d.z); if(kind==3&&f>.45) w*=step(.45,h1(floor(t*16.)+id))*1.5; return true;`, sh);
  const sky = full(sh + `void main(){ float a=.66*Env; vec3 c=vec3(.010,.008,.055)*a; float n=nz(vec3(q*vec2(.62,.72)+vec2(T*.03,-T*.02),T*.05)).r;
   for(int i=0;i<8;i++){ float u=T-Sh[i].z; if(u<0.||u>1.5) continue; vec2 d=q-Sh[i].xy+vec2(0,u*.04); vec3 h=Sh[i].w==1.?vec3(1.,.42,.05):hue(Sk[i].y); float R=Sk[i].x*.30*(1.-exp(-u*5.)), r=length(d)-n*.09; float k=(1.-S(.25,1.3,u))*Env; for(int j=0;j<3;j++){ float rr=R*(1.25-.33*float(j)), al=S(rr,rr-.004,r)*.13*k; c=mix(c,h*mix(.55,1.,float(j)*.5),al); a=max(a,a+(1.-a)*al); } }
   vec2 g=q*13., id=floor(g); float hh=h1(id.x*7.1+id.y*31.7); vec2 f=abs(fract(g)-.5-.5*(vec2(h1(hh*91.),h1(hh*57.))-.5)); float tw=.09*(.5+.5*sin(T*5.+hh*40.))*step(.72,hh); float sr=sqrt(f.x)+sqrt(f.y); float sa=S(sqrt(tw)*1.45,sqrt(tw)*1.45-.05,sr)*Env*step(.01,tw); c=mix(c,vec3(.80,.86,1.),sa); a=max(a,sa); o=vec4(c,a); }`);
  FX.Fireworks = { dur: 3.9, bloom: .22, cut: .75, draw(t, env) {
    const u = { Sh: shells.flatMap(s => s.slice(0, 4)), Sk: shells.flatMap(s => [s[4], s[5]]) }; blend(OVER); use(sky, u); tri();
    for (const b of shells) burst(b[0], b[1], .15 * b[4], clamp((t - b[2]) / .30), [1, 1, .92], [[1, .72, .12], [1, .35, .45], [.35, .72, 1], [.72, .42, 1], [.45, 1, .82]][b[5]]);
    drawSparks(P, 260 * 8, u, 8, .026);
    const k = spring(t - .74, 8, 4.5); if (t > .74) card(toNotch({ x: 0, y: .1 + .006 * Math.sin(t * 2), s: .34 * k, ry: .5 * Math.exp(-(t - .74) * 2) + .10 * Math.sin(t * 1.7), rx: .06 * Math.sin(t * 1.3), a: clamp((t - .74) / .06), lit: 1, rim: [1, .72, .15, 1.4 * Math.exp(-(t - .74) * 1.6)] }, t, 3.2));
  } };
}

// ================= METEOR: a burning rock with a tail of plasma, a hit, a wall of dust =================
{
  const RED = [[.20, .012, .075], [.36, .02, .08], [.60, .04, .07], [.09, .006, .05]], DUST = [[.175, .075, .115], [.42, .20, .19], [.80, .50, .36], [.065, .022, .055]];
  const hit = 1.12, from = [1.25, .66], at = [-.04, -.24], dl = Math.hypot(from[0] - at[0], from[1] - at[1]), dir = [(from[0] - at[0]) / dl, (from[1] - at[1]) / dl];
  const pos = t => { const k = clamp(t / hit), e = k * (.42 + .58 * k); return [mix(from[0], at[0], e), mix(from[1], at[1], e)]; };
  const tail = volume(`uniform vec2 Hd, Dr; uniform float Pw; vec4 last;
   float dens(vec3 p){ vec2 v=p.xy-Hd; float s=dot(v,Dr); vec2 r2=vec2(dot(v,vec2(-Dr.y,Dr.x)),p.z); if(s<-.14||s>1.5) return 0.; float r=length(r2), R=.075+.12*pow(max(s,0.),.75); if(r>R*2.) return 0.;
    vec3 u=vec3(s*1.1-T*3.4, r2*2.4); wq=u; vec4 n=nz(u); vec4 m=nz(u*vec3(2.1,2.3,2.3)+n.r*.35); float f=1.-r/R-S(.03,-.11,s)*1.4; last=vec4(s,r/R,n.r,m.g); return clamp((f*1.2+(n.r-.5)*1.5+(m.g-.5)*1.3)*1.6,0.,1.)*exp(-max(s,0.)*1.3)*Pw*1.5; }
   void light(vec3 p,float d,out float sh,out float ht){ ht=(1.55-last.y*1.05)*exp(-max(last.x,0.)*1.55)+(last.w-.45)*.55*exp(-max(last.x,0.)*.6); sh=.2+.6*last.w; }`, 24);
  const dust = volume(`uniform float U; vec4 last;
   float dens(vec3 p){ vec3 c=p-vec3(${at[0]},${at[1]}-.05,0); float e=1.-exp(-U*2.6), y=c.y; if(y<-.06) return 0.; vec2 g=vec2(c.x,c.z*1.5); float r=length(g);
    float Rr=.74*e, th=.06+.10*e, lump=abs(sin(c.x*7.5+.9))*.62+abs(sin(c.x*13.1-c.z*5.))*.30, ring=1.-length(vec2(r-Rr,(y-.01)*(1.75-lump)*.95))/th; float cap=1.-length(vec2(r/(.10+.17*e), (y-.40*e)/(.06+.13*e))), stem=1.-r/(.05+.05*e)-S(.36*e,.42*e,y)*2.; float col=max(cap,stem);
    float s=max(ring,col*1.1); if(s<-.7) return 0.; vec3 w=c*vec3(1.,1.1,1.)*(1.35/(.55+.75*e))+vec3(.3,.1,.2); wq=w+vec3(0,-U*.10,0); vec4 n=nz(wq); vec4 m=nz(w*2.7+n.b*.3); float d=(s+(n.r-.5)*1.5+(m.g-.5)*.40); last=vec4(r,y,n.r,m.g); return clamp(d*1.9,0.,1.)*S(-.06,.01,y)*exp(-max(U-.45,0.)*1.5)*1.3; }
   void light(vec3 p,float d,out float sh,out float ht){ vec4 a=last; float up=dens(p+vec3(-.04,.07,.05)); last=a; ht=exp(-U*2.6)*(1.5-a.y*2.0)+(a.z-.5)*1.1*exp(-U*2.0); sh=.42+ball()+(a.y-.07)*2.4; }`, 30);
  const bits = sparks(`float u=t-${hit}; if(u<=0.) return false; float a=h1(id)*3.1416, s=pow(h1(id+.4),1.6)*1.5+.25, up=.45+1.2*h1(id+.2), life=.7+1.5*h1(id+.9); if(u>life) return false; float e=(1.-exp(-1.5*u))/1.5;
   p=vec2(${at[0]},${at[1]})+vec2(cos(a)*s,sin(a)*s*up*.62+.12)*e; p.y-=.62*u*u; float fl=${at[1]}-.07-.10*h1(id+.6); if(p.y<fl) p.y=fl+abs(fl-p.y)*.12*exp(-u); float f=1.-u/life; col=fire(.30+1.2*f*f); w=(.0030+.0085*pow(h1(id+.55),3.))*min(1.,f*2.2); return true;`);
  const bg = full(`uniform vec2 Hd; uniform float U, Gl; void main(){ float a=.60*Env; vec3 c=vec3(.028,.008,.055)*a; float d=length(q-Hd), w=1.5/Res.y; for(int i=0;i<3;i++){ float R=(.36-.10*float(i))*(1.+.05*sin(T*30.+float(i)*2.))*Gl; float al=S(R,R-w*2.,d)*.20; c=mix(c,vec3(1.,.36,.04),al); a+=(1.-a)*al; }
   if(U>0.){ vec2 g=(q-vec2(${at[0]},${at[1]}-.06))*vec2(1.,3.1); float r=length(g), R=1.7*(1.-exp(-U*2.6)), th=.13*exp(-U*2.6); float ri=S(th,th-.012,abs(r-R)); vec3 rc=mix(vec3(1.,.62,.08),vec3(1.,.96,.72),S(th*.45,th*.40,abs(r-R))); c=mix(c,rc,ri); a=max(a,ri);
     float cr=nz(vec3(g*.62,.3)).a, reach=.95*(1.-exp(-U*5.)), wd=.035*(1.-r/reach)*exp(-U*.35); float k=S(1.-wd,1.-wd+.010,cr)*step(r,reach)*Env; c=mix(c,fire(1.35*exp(-U*.8)*(1.-r*.5)),k); a=max(a,k);
     float sc=S(.30,.29,r*(1.+.25*nz(vec3(g*1.2,.6)).r))*Env; c=mix(c,vec3(.10,.018,.045),sc*.9); a=max(a,sc*.9); } o=vec4(c,a); }`);
  FX.Meteor = { dur: 3.7, bloom: .22, shake: t => { const u = t - hit; return u < 0 ? [0, 0] : [Math.sin(u * 71) * .016 * Math.exp(-u * 5), Math.cos(u * 83) * .020 * Math.exp(-u * 5)]; }, draw(t, env) {
    const h = pos(t), u = t - hit, fly = u < 0; blend(OVER); use(bg, { Hd: h, U: Math.max(u, 0), Gl: fly ? 1 : Math.exp(-u * 5) }); tri();
    if (fly) { fog(tail, { Hd: h, Dr: dir, Pw: 1 }, [-.4, .4], RED); card({ x: h[0], y: h[1], s: .15, rz: -t * 5.5, ry: t * 4, rx: t * 2.6, heat: .8, lit: 1, rim: [1, .5, .2, 1.6] }); return; }
    fog(dust, { U: u }, [-.75, 0], DUST); drawSparks(bits, 330, {}, 6, .016);
    const k = out((u - .12) / 1.0, 4); if (u > .1) card(toNotch({ x: at[0] * (1 - k), y: mix(-.27, .04, k), s: mix(.14, .34, k), rx: (1 - k) * 1.5, ry: (1 - k) * 2.6 + .08 * Math.sin(t * 2), heat: Math.exp(-(u - .1) * 2.6), a: clamp((u - .1) / .15), lit: .95, rim: [1, .5, .2, 1.3 * Math.exp(-u * 1.4)] }, t, 3.05));
    fog(dust, { U: u + .5 }, [.16, .75], DUST); burst(at[0], at[1], .62, clamp(u / .34)); rush(at[0], at[1], .34, clamp(u / .42));
  } };
}

// ================= VOLCANO: rock, lava, and an ash column lit from inside =================
{
  const cx = .0, cy = -.205, boom = .62, ASH = [[.070, .030, .085], [.185, .085, .165], [.42, .23, .30], [.028, .010, .045]];
  const rock = full(`uniform float Up, Ht; void main(){ vec2 p=q-vec2(${cx},${cy}-(1.-Up)*.42); float ax=abs(p.x), w=1.3/Res.y; float line=-pow(max(ax-.085,0.),.80)*.62-.030*S(.085,.0,ax)+.010*sin(p.x*46.)*S(.09,.13,ax)+.006*sin(p.x*113.+1.); float dn=line-p.y, a=S(-w,w,dn); if(a<=0.){ o=vec4(0); return; }
   vec2 s=vec2(p.x*1.5/(.55+dn*1.2),dn*.95+ax*.25); float h=nz(vec3(s*vec2(1.,.62),.31)).r, hl=nz(vec3((s+vec2(-.035,-.045))*vec2(1.,.62),.31)).r, li=.5+(h-hl)*2.6-p.x*.55; vec3 c=paint(li,vec3(.040,.014,.045),vec3(.115,.040,.075),vec3(.27,.095,.105)); float warm=exp(-dn*7.)*Ht; c=mix(c,vec3(.62,.07,.04),S(.40,.44,warm*(.6+li*.5)*exp(-ax*5.))*.75);
   for(int i=0;i<5;i++){ float f=float(i)-2., len=clamp((T-.35-.10*abs(f))*.62,0.,.75), y=dn/.42; float cx_=f*(.022+dn*.42)+.020*sin(dn*17.+f*2.3)*S(0.,.12,dn); float wd=(.0095+.016*S(0.,.4,dn))*(1.+.28*sin(dn*42.-T*7.+f*3.))*S(len,len-.05,dn); float d=abs(p.x-cx_)/max(wd,.0001); if(wd>.0004){ float e=1.4*w/wd; vec3 l=mix(vec3(1.,.90,.42),vec3(1.,.50,.03),S(.32-e,.32+e,d)); l=mix(l,vec3(1.,.16,.02),S(.68-e,.68+e,d)); l=mix(l,vec3(.25,.012,.05),S(1.-e,1.+e,d)); c=mix(c,l,S(1.28+e,1.28-e,d)*Up); } }
   float lip=S(.022,.018,dn)*S(.115,.10,ax); c=mix(c,fire(.9+.5*sin(p.x*60.+T*9.)*.4+.3*Ht),lip*step(.15,Ht)); c=mix(vec3(.018,.006,.035),c,S(.0045,.0045+w*2.,dn)); o=vec4(c,1.)*a; }`);
  const plume = volume(`uniform float U, Op; vec4 last;
   float dens(vec3 p){ vec3 c=p-vec3(${cx},${cy},0); float top=.95*(1.-exp(-U*1.7)); if(c.y<-.05||c.y>top+.28) return 0.; float y=max(c.y,0.), R=.052+.24*pow(y,.85)+.17*S(top-.38,top,y)*S(.12,.5,top); c.x-=.10*y*y; float r=length(c.xz)/R; if(r>1.9) return 0.;
    float a=y*3.2; c.xz=rot(a)*c.xz; vec3 w=c*vec3(1.55,1.25,1.55)-vec3(0,T*.62,0); wq=w; vec4 n=nz(w); vec4 m=nz(w*2.35-vec3(0,T*.35,0)+n.b*.25); vec4 k=nz(w*5.1); float d=1.-r+(n.r-.5)*1.7+(m.g-.5)*.35-S(top-.10,top+.2,c.y)*1.4; last=vec4(y,r,n.r,m.g); return clamp(d*2.8+.05,0.,1.)*2.6*Op; }
   void light(vec3 p,float d,out float sh,out float ht){ vec4 a=last; float up=dens(p+vec3(-.05,.085,.06)); last=a; ht=exp(-a.x*4.6)*(1.75-a.y*1.1)+(a.z-.55)*.8*exp(-a.x*3.0); sh=.40+ball()+(a.x-.35)*.35; }`, 34);
  const lava = sparks(`float life=1.0+1.3*h1(id+.9), born=${boom}+h1(id+.13)*2.1-.02, u=t-born; if(u<=0.||u>life||born>3.0) return false; float pw=1.+.8*exp(-(born-${boom})*2.6), a=(h1(id)-.5)*1.05*(.5+h1(id+.7)), s=(.62+.62*h1(id+.4))*pw; p=vec2(${cx},${cy})+vec2(sin(a)*s*.80,cos(a)*s)*u; p.y-=.72*u*u; float ax=abs(p.x), gr=${cy}-pow(max(ax-.085,0.),.8)*.62; if(p.y<gr){ p.y=gr; }
   float f=1.-u/life; col=fire(.38+1.05*f); w=(.0034+.0125*pow(h1(id+.55),4.))*min(1.,f*2.5); return true;`);
  const bg = full(`uniform float Ht; void main(){ float d=length((q-vec2(${cx},${cy}+.08))*vec2(.85,1.)), a=.60*Env; vec3 c=vec3(.030,.008,.045)*a; for(int i=0;i<3;i++){ float R=(.62-.16*float(i))*Ht*(1.+.03*sin(T*11.+float(i)*2.)), al=S(R,R-.004,d)*.17*Env; c=mix(c,vec3(1.,.22,.03),al); a+=(1.-a)*al; } o=vec4(c,a); }`);
  FX.Volcano = { dur: 4.0, bloom: .22, shake: t => { const u = t - boom, g = clamp(t / boom) * (u < 0 ? .25 : Math.exp(-u * 1.8)); return [Math.sin(t * 67) * .007 * g, Math.cos(t * 79) * .008 * g]; }, draw(t, env) {
    const u = t - boom, end = 1 - ease((t - 3.45) / .5), ht = (u < 0 ? .35 * ease(t / boom) : .75 + .7 * Math.exp(-u * 2)) * end, up = out(t / .55) * end; blend(OVER); use(bg, { Ht: ht }); tri();
    if (u > 0) fog(plume, { U: u, Op: end }, [-.55, .45], ASH);
    const c = (() => { const k = clamp(u / 1.25), e = out(k, 3); return { x: Math.sin(k * 3.14) * -.10, y: cy + (0.10 - cy) * e + .10 * Math.sin(k * 3.14), s: mix(.05, .35, e), rz: (1 - e) * 5.5, ry: (1 - e) * 3 + .10 * Math.sin(t * 1.6), rx: (1 - e) * 1.5, heat: Math.exp(-u * 2.1), a: clamp(u / .05), lit: .95, rim: [1, .42, .12, .5 + 1.3 * Math.exp(-u * 1.3)] }; })();
    drawSparks(lava, 420, {}, 7, .015); if (u > 0) card(toNotch(c, t, 3.3));
    blend(OVER); use(rock, { Up: up, Ht: ht }); tri(); burst(cx, cy + .03, .34, clamp(u / .28)); rush(cx, cy + .05, .30, clamp(u / .40));
  } };
}

// ================= GENIE: a gold lamp and smoke that becomes your photo =================
{
  const lampAt = [.02, -.37], MAGIC = [[.075, .040, .50], [.045, .28, .95], [.27, .82, 1], [.030, .012, .20]];
  const lamp = full(`uniform float Up; const vec2 L=vec2(${lampAt[0]},${lampAt[1]});
   float sm(float a,float b,float k){ float h=clamp(.5+.5*(b-a)/k,0.,1.); return mix(b,a,h)-k*h*(1.-h); }
   float sdE(vec3 p,vec3 r){ float a=length(p/r), b=length(p/(r*r)); return a*(a-1.)/b; }
   float cap(vec3 p,vec3 a,vec3 b,float r1,float r2){ vec3 pa=p-a, ba=b-a; float h=clamp(dot(pa,ba)/dot(ba,ba),0.,1.); return length(pa-ba*h)-mix(r1,r2,h); }
   float map(vec3 p){ float d=sdE(p,vec3(.135,.052,.095)); d=sm(d,cap(p,vec3(-.09,.005,0),vec3(-.185,.022,0),.030,.017),.03); d=sm(d,cap(p,vec3(-.185,.022,0),vec3(-.255,.075,0),.017,.0115),.016); d=max(d,-(length(p-vec3(-.262,.082,0))-.0115));
     vec3 h=p-vec3(.158,.022,0); h.xy=rot(.25)*h.xy; float t=length(vec2(length(h.xy*vec2(1.,1.25))-.050,h.z))-.0085; d=sm(d,t,.012); float lid=sdE(p-vec3(0,.043,0),vec3(.062,.034,.052)); d=min(d,lid); d=sm(d,length(p-vec3(0,.086,0))-.0105,.010); d=min(d,length(vec2(length(p.xz)-.064,p.y-.043))-.0055);
     float r=length(p.xz*vec2(1.,1.25)); float ft=max(abs(p.y+.060)-.016, r-(.026+.55*max(0.,-.052-p.y)*1.6)); d=sm(d,ft-.003,.02); d=min(d,max(abs(p.y+.080)-.004, r-.068)-.003); return d; }
   vec3 env(vec3 r){ float up=r.y*.5+.5; vec3 c=mix(vec3(.035,.02,.05),vec3(.20,.17,.24),up); c+=vec3(1.7,1.55,1.35)*S(.80,.93,dot(r,normalize(vec3(-.55,.7,.45)))); c+=vec3(.75,.85,1.3)*S(.86,.97,dot(r,normalize(vec3(.85,.25,.4)))); c+=vec3(.55,.28,1.2)*S(.2,1.,r.y)*.55*Env; c+=vec3(.9,.5,.2)*S(.05,.0,abs(r.y+.12))*.30; return c; }
   void main(){ vec2 uv=q-L+vec2(0,(1.-Up)*.35); o=vec4(0); if(abs(uv.x)>.30||uv.y>.13||uv.y<-.12) return; float sd=length(uv*vec2(.42,1.)-vec2(0,-.082)); 
    vec3 ro=vec3(uv,1.), rd=normalize(vec3(uv*.10,-1.)); ro.yz=rot(-.20)*ro.yz; rd.yz=rot(-.20)*rd.yz; ro.xz=rot(-.32+.10*sin(T*.9))*ro.xz; rd.xz=rot(-.32+.10*sin(T*.9))*rd.xz; float t=.55, d=1., md=1.; for(int i=0;i<64;i++){ d=map(ro+rd*t); md=min(md,d); if(d<.0004||t>1.6) break; t+=d*.85; }
    float a=S(.0040+1.2/Res.y,.0040,md); float shd=.40*S(.066,.063,length(uv*vec2(.42,1.6)-vec2(0,-.145))); if(a<=0.){ o=vec4(0,0,0,shd)*Up; return; } if(md>.0012){ o=vec4(vec3(.050,.010,.035)*a,max(a,shd))*Up; return; } vec3 p=ro+rd*t; vec2 e=vec2(.0008,0); vec3 n=normalize(vec3(map(p+e.xyy)-map(p-e.xyy),map(p+e.yxy)-map(p-e.yxy),map(p+e.yyx)-map(p-e.yyx)));
    vec3 r=reflect(rd,n); float df=dot(n,normalize(vec3(-.45,.75,.55))), F=1.-max(0.,dot(-rd,n)); vec3 c=mix(vec3(.36,.075,.035),vec3(.86,.30,.02),S(-.12,-.08,df)); c=mix(c,vec3(1.,.60,.05),S(.34,.38,df)); c=mix(c,vec3(1.,.92,.52),S(.80,.83,max(0.,dot(r,normalize(vec3(-.50,.62,.60)))))); c=mix(c,vec3(.50,.16,.55),S(.62,.66,F)*S(.1,-.1,n.x*-1.)*.75);
     float bd=abs(p.y-.012); if(length(p.xz)<.14&&p.y<.03) c=mix(c,vec3(.45,.10,.03),S(.0030,.0020,abs(bd-.012))); vec2 jw=p.xy-vec2(0.,-.006); float jr=length(jw*vec2(1.,1.15)); if(p.z>0.){ c=mix(c,vec3(.45,.10,.03),S(.0225,.0215,jr)); c=mix(c,vec3(.86,.02,.16),S(.0175,.0165,jr)); c=mix(c,vec3(1.,.72,.78),S(.0050,.0040,length(jw-vec2(-.005,.006)))); }
     c=mix(vec3(.050,.010,.035),c,S(.0012,.0004,md)); o=vec4(c*a,max(a,shd))*Up; }`);
  const tip = [lampAt[0] - .245, lampAt[1] + .088];
  const smoke = volume(`uniform float U, Op; vec4 last; const vec2 tip=vec2(${tip[0]},${tip[1]});
   float dens(vec3 p){ float y=p.y-tip.y, top=.98*(1.-exp(-U*1.6)); if(y<-.01||y>top+.06) return 0.; float k=S(.0,.40,y); vec2 c=vec2(mix(tip.x,0.,k)+.055*sin(y*9.-T*2.3)*k*(1.-.4*k), .05*cos(y*9.-T*2.3)*k); float R=.010+.055*S(0.,.2,y)+.27*S(.14,.42,y)*(1.-.45*S(.62,.95,y)); vec3 v=vec3(p.x-c.x,y,p.z-c.y); float r=length(v.xz)/R; if(r>1.7) return 0.;
    v.xz=rot(-r*.35+T*.9-y*2.4)*v.xz; vec3 w=vec3(v.x*1.5,v.y*1.35-T*.46,v.z*1.5); wq=w; vec4 n=nz(w); vec4 m=nz(w*2.2); float hollow=S(.75,.05,r)*S(.18,.36,y)*1.05; float d=.80-r+(n.r-.5)*1.5+(m.g-.5)*.35-hollow*.0-S(top-.12,top+.05,y)*1.1; last=vec4(y,r,n.r,m.a); return clamp(d*1.15,0.,1.)*mix(1.6,.90,S(0.,.25,y))*Op; }
   void light(vec3 p,float d,out float sh,out float ht){ vec4 a=last; float up=dens(p+vec3(-.05,.07,.06)); last=a; ht=0.; sh=.46+ball()+(a.y-.5)*.25; }`, 30);
  const gold = stars(`float life=1.5, u=mod(t*.55+h1(id)*life,life)/life, born=t-u*life/.55; if(born<.28||born>3.1) return false; float y=u*.86, k=S(.0,.40,y), R=.012+.06*S(0.,.2,y)+.27*S(.14,.42,y)*(1.-.4*S(.6,.9,y)); float a=h1(id+.3)*6.283+t*(2.2+h1(id+.5))-y*7.; float rr=R*(.55+.75*h1(id+.8)); p=vec2(mix(${tip[0]},0.,k)+.055*sin(y*9.-t*2.3)*k*(1.-.4*k)+cos(a)*rr, ${tip[1]}+y+sin(a)*rr*.16);
   float tw=.35+.65*pow(.5+.5*sin(t*13.+id*7.),3.); col=vec3(1.,.72,.10); w=(.009+.024*pow(h1(id+.6),3.))*tw*S(0.,.05,u)*S(1.,.75,u); return true;`);
  const bg = full(`uniform float K; void main(){ float d=length((q-vec2(0,.08))*vec2(.8,1.)), a=.62*Env; vec3 c=vec3(.020,.008,.075)*a; for(int i=0;i<3;i++){ float R=(.66-.15*float(i))*K*(1.+.02*sin(T*4.+float(i)*2.)), al=S(R,R-.004,d)*.15*Env; c=mix(c,vec3(.20,.16,1.),al); a+=(1.-a)*al; } o=vec4(c,a); }`);
  FX.Genie = { dur: 4.2, bloom: .22, draw(t, env) {
    const end = 1 - ease((t - 3.55) / .5), up = out(t / .5, 4) * end, u = Math.max(0, t - .32), form = ease((t - 1.0) / .9); blend(OVER); use(bg, { K: .3 + form }); tri();
    fog(smoke, { U: u, Op: end }, [-.36, 0], MAGIC); blend(OVER); use(lamp, { Up: up }); tri();
    card(toNotch({ x: .012 * Math.sin(t * 1.9), y: mix(-.02, .085, form) + .008 * Math.sin(t * 2.3), s: .33 * (.35 + .65 * form), ry: (1 - form) * -4.2 + .16 * Math.sin(t * 1.5), rz: (1 - form) * .5, rx: .05 * Math.sin(t * 1.9), a: clamp((t - 1.0) / .45), lit: .95, rim: [.45, .35, 1, .5 + 1.1 * (1 - form)] }, t, 3.45));
    if (t > 1) rush(0, .08, .26, clamp((t - 1.15) / .5), [.75, .95, 1]); drawStars(gold, 260);
  } };
}
