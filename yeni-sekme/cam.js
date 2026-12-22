// Sıvı cam: duvar kağıdı ve saat bir dokuya çizilir, paneller bu dokuyu Snell yasasıyla kırar.
const FS = `#version 300 es
precision highp float;
uniform sampler2D doku;
uniform vec2 R, isik;       // tuval boyutu, ışık yönü
uniform float o;            // devicePixelRatio
uniform vec4 P[2], damla;   // merkez + yarı boyut
uniform float r[2], damlaR, damlaGuc;
out vec4 renk;

float kutu(vec2 p, vec4 k, float r) {
  vec2 q = abs(p - k.xy) - k.zw + r;
  return length(max(q, 0.)) + min(max(q.x, q.y), 0.) - r;
}
float panel(vec2 p) { // yumuşak birleşim: yaklaşan camlar sıvı gibi kaynaşır
  float a = kutu(p, P[0], r[0]), b = kutu(p, P[1], r[1]), k = 46. * o;
  float h = max(k - abs(a - b), 0.) / k;
  return min(a, b) - h * h * k * .25;
}
float lens(vec2 p) { return kutu(p, damla, damlaR); }

vec3 ornek(vec2 p, float lod) { // mip karelerini gizleyen 4 örnekli bulanıklık
  vec2 e = vec2(.5, -.5) * exp2(lod);
  return (textureLod(doku, (p + e.xx) / R, lod).rgb + textureLod(doku, (p + e.xy) / R, lod).rgb
        + textureLod(doku, (p + e.yx) / R, lod).rgb + textureLod(doku, (p + e.yy) / R, lod).rgb) * .25;
}
// Kenarı dışbükey, ortası düz cam. n.xy dışa bakar; h ışının cam içinde aldığı yol.
vec3 normal(float d, vec2 g, float kenar, float kalin, out float h) {
  float t = clamp(-d / kenar, .015, 1.), u = 1. - t, k = 1. - u * u * u * u;
  h = kalin * pow(k, .25);
  return normalize(vec3(g * kalin / kenar * u * u * u * pow(k, -.75), 1.));
}
vec2 kir(vec3 n, float h, float indis) {
  vec3 q = refract(vec3(0, 0, -1), n, 1. / indis);
  return q.xy / -q.z * h;
}
float parlak(vec3 n, float d) { // kenar yansıması: ışığa bakan ve karşı köşe
  float egim = length(n.xy), yon = dot(n.xy / max(egim, 1e-4), isik);
  float cizgi = smoothstep(2.2 * o, .4 * o, -d) * smoothstep(.3, .85, egim);
  return cizgi * (.16 + .85 * pow(max(yon, 0.), 3.) + .5 * pow(max(-yon, 0.), 4.))
       + .2 * pow(egim, 3.) * pow(max(yon, 0.), 2.);
}
vec3 sahne(vec2 p, float ekLod) {
  float d = panel(p);
  vec3 dis = ekLod > 0. ? ornek(p, ekLod) : texture(doku, p / R).rgb;
  float golge = panel(p - vec2(0, 14. * o));
  dis *= 1. - .38 * exp(-max(golge, 0.) / (20. * o));
  if (d > 1.) return dis;
  vec2 e = vec2(1, 0);
  vec2 g = vec2(panel(p + e.xy) - panel(p - e.xy), panel(p + e.yx) - panel(p - e.yx));
  g /= max(length(g), 2.); // birleşme boynunda eğim azalır, yüzey düzleşir
  float h; vec3 n = normal(d, g, 26. * o, 46. * o, h);
  float lod = 1.6 + log2(o);
  vec3 c = vec3(ornek(p + kir(n, h, 1.44), lod).r, ornek(p + kir(n, h, 1.5), lod).g, ornek(p + kir(n, h, 1.57), lod).b);
  c = mix(vec3(dot(c, vec3(.2126, .7152, .0722))), c, 1.2);
  c = mix(c, vec3(.03, .13, .16), .3) + parlak(n, d);
  return mix(dis, c, clamp(.5 - d, 0., 1.));
}
void main() {
  vec2 p = vec2(gl_FragCoord.x, R.y - gl_FragCoord.y);
  vec3 c = sahne(p, 0.);
  float d = lens(p);
  if (damlaGuc > .01 && d < 1.) {
    vec2 e = vec2(1, 0);
    vec2 g = vec2(lens(p + e.xy) - lens(p - e.xy), lens(p + e.yx) - lens(p - e.yx));
    g /= max(length(g), 1e-4);
    float h; vec3 n = normal(d, g, 20. * o, 30. * o, h);
    vec3 k = vec3(sahne(p + kir(n, h, 1.44), 0.).r, sahne(p + kir(n, h, 1.5), 0.).g, sahne(p + kir(n, h, 1.57), 0.).b);
    c = mix(c, k * 1.08 + .07 + parlak(n, d), clamp(.5 - d, 0., 1.) * damlaGuc);
  }
  renk = vec4(c, 1);
}`;
const VS = `#version 300 es
void main() { gl_Position = vec4(vec2(gl_VertexID & 1, gl_VertexID >> 1) * 4. - 1., 0, 1); }`;

const tuval = document.getElementById('tuval');
const gl = !matchMedia('(prefers-reduced-transparency: reduce)').matches
  && tuval.getContext('webgl2', { alpha: false, antialias: false });
if (gl) baslat(); // yoksa stil.css içindeki backdrop-filter camı kalır

function baslat() {
  const prog = gl.createProgram();
  for (const [tip, kod] of [[gl.VERTEX_SHADER, VS], [gl.FRAGMENT_SHADER, FS]]) {
    const s = gl.createShader(tip);
    gl.shaderSource(s, kod); gl.compileShader(s); gl.attachShader(prog, s);
  }
  gl.linkProgram(prog);
  if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) return console.error('Cam gölgelendiricisi derlenemedi', gl.getProgramInfoLog(prog));
  gl.useProgram(prog);
  const U = ad => gl.getUniformLocation(prog, ad);
  const u = Object.fromEntries(['R', 'isik', 'o', 'P', 'r', 'damla', 'damlaR', 'damlaGuc'].map(ad => [ad, U(ad)]));
  gl.bindTexture(gl.TEXTURE_2D, gl.createTexture());
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.MIRRORED_REPEAT);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.MIRRORED_REPEAT);

  const sade = matchMedia('(prefers-reduced-motion: reduce)');
  const yay = (x = 0) => ({ x, v: 0, hedef: x });
  const paneller = [...document.querySelectorAll('.cam')].map(el => ({ el, x: yay(), y: yay(), bas: yay(), kutu: null }));
  const damla = { x: yay(), y: yay(), w: yay(), h: yay(), guc: yay() };
  const duvar = new Image(), arka = document.createElement('canvas');
  const isik = { x: yay(-.6), y: yay(-.8) };
  let kare = 0, son = 0, kalan = 0, dokuEski = true, tutulan = null;

  function adim(s, dt, sert, sonum) {
    if (sade.matches) { s.x = s.hedef; s.v = 0; return false; }
    s.v += ((s.hedef - s.x) * sert - s.v * sonum) * dt; s.x += s.v * dt;
    if (Math.abs(s.v) + Math.abs(s.hedef - s.x) > .003) return true;
    s.x = s.hedef; s.v = 0; return false;
  }

  function dokuyuCiz(o) {
    const W = arka.width = tuval.width, H = arka.height = tuval.height, c = arka.getContext('2d');
    const k = Math.max(W / duvar.naturalWidth, H / duvar.naturalHeight), w = duvar.naturalWidth * k, h = duvar.naturalHeight * k;
    c.drawImage(duvar, (W - w) / 2, (H - h) / 2, w, h);
    c.scale(o, o); c.fillStyle = '#f4fbfa'; c.shadowColor = '#03141a99'; c.shadowBlur = 14 * o;
    for (const id of ['saat', 'tarih']) { // saat dokuda olduğu için cam onu da kırar
      const el = document.getElementById(id), st = getComputedStyle(el), a = document.createRange();
      a.selectNodeContents(el);
      const b = a.getBoundingClientRect();
      c.font = `${st.fontWeight} ${st.fontSize} ${st.fontFamily}`; c.letterSpacing = st.letterSpacing === 'normal' ? '0px' : st.letterSpacing;
      c.fillText(el.textContent, b.left, b.top + c.measureText('0').fontBoundingBoxAscent);
    }
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, arka);
    gl.generateMipmap(gl.TEXTURE_2D);
  }

  function olc() {
    for (const p of paneller) {
      p.el.style.transform = '';
      const b = p.el.getBoundingClientRect();
      p.kutu = b.width ? { x: b.left + b.width / 2, y: b.top + b.height / 2, w: b.width / 2, h: b.height / 2, r: parseFloat(getComputedStyle(p.el).borderRadius) } : null;
    }
  }

  function ciz(an) {
    kare = 0;
    const o = devicePixelRatio, W = Math.round(innerWidth * o), H = Math.round(innerHeight * o);
    if (dokuEski) {
      tuval.width = W; tuval.height = H; gl.viewport(0, 0, W, H);
      olc(); dokuyuCiz(o); dokuEski = false;
    }
    // Yay adımı sabit 4 ms: her ekran hızında aynı davranır
    let hareket = true; kalan += son ? Math.min(an - son, 40) : 4; son = an;
    for (; kalan >= 4; kalan -= 4) {
      hareket = false;
      for (const p of paneller) {
        const t = tutulan?.p === p;
        for (const s of [p.x, p.y]) hareket = adim(s, .004, t ? 700 : 210, t ? 38 : 13) || hareket;
        hareket = adim(p.bas, .004, 420, 16) || hareket;
      }
      for (const s of [damla.x, damla.y, damla.w, damla.h]) hareket = adim(s, .004, 380, 25) || hareket;
      hareket = adim(damla.guc, .004, 300, 30) || hareket;
      for (const s of [isik.x, isik.y]) hareket = adim(s, .004, 90, 19) || hareket;
    }
    const P = [], r = [];
    for (const { el, x, y, bas, kutu } of paneller) {
      if (!kutu) { P.push(-9e4, -9e4, 1, 1); r.push(1); continue; }
      // Hız yönünde uzar, dik yönde incelir: hacim korunur
      const sx = Math.min(Math.abs(x.v) / 9000, .12), sy = Math.min(Math.abs(y.v) / 5000, .3);
      const w = kutu.w * (1 + sx - sy * .25) + bas.x * 5, h = kutu.h * (1 + sy - sx) + bas.x * 5;
      P.push((kutu.x + x.x) * o, (kutu.y + y.x) * o, w * o, h * o);
      r.push(Math.min(kutu.r + bas.x * 5, w, h) * o);
      el.style.transform = x.x || y.x ? `translate(${x.x}px, ${y.x}px)` : '';
    }
    const D = paneller[1], g = Math.max(damla.guc.x, 0), dw = damla.w.x + Math.min(Math.abs(damla.x.v) / 60, 14), dh = damla.h.x - Math.min(Math.abs(damla.x.v) / 130, 7);
    const b = Math.max(.6 + .4 * g, .1);
    gl.uniform2f(u.R, W, H); gl.uniform1f(u.o, o);
    const l = Math.hypot(isik.x.x, isik.y.x) || 1; gl.uniform2f(u.isik, isik.x.x / l, isik.y.x / l);
    gl.uniform4fv(u.P, P); gl.uniform1fv(u.r, r);
    gl.uniform4f(u.damla, (damla.x.x + D.x.x) * o, (damla.y.x + D.y.x) * o, Math.max(dw * b, 1) * o, Math.max(dh * b, 1) * o);
    gl.uniform1f(u.damlaR, Math.max(Math.min(30, dw * b, dh * b), 1) * o); gl.uniform1f(u.damlaGuc, Math.min(g, 1));
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    if (hareket) iste(); else son = 0;
  }
  const iste = () => { kare ||= requestAnimationFrame(ciz); };
  const yenile = () => { dokuEski = true; iste(); };

  // Camı tutup çekme: tıklamayı bozmamak için 6 px sonra başlar
  addEventListener('pointerdown', e => {
    const p = paneller.find(p => p.el.contains(e.target));
    if (!p || e.button || e.target.value) return;
    tutulan = { p, x: e.clientX, y: e.clientY, cekti: false }; p.bas.hedef = 1; iste();
  });
  addEventListener('pointermove', e => {
    isik.x.hedef = e.clientX / innerWidth - .5; isik.y.hedef = e.clientY / innerHeight - .9; iste();
    if (!tutulan) return;
    const dx = e.clientX - tutulan.x, dy = e.clientY - tutulan.y;
    if (!tutulan.cekti && Math.hypot(dx, dy) < 6) return;
    if (!tutulan.cekti) { tutulan.cekti = true; tutulan.p.el.setPointerCapture(e.pointerId); }
    const k = 1 / (1 + Math.hypot(dx, dy) / 1400); // uzaklaştıkça direnir
    tutulan.p.x.hedef = dx * k; tutulan.p.y.hedef = dy * k;
  });
  const birak = () => {
    if (!tutulan) return;
    const { p, cekti } = tutulan; tutulan = null;
    p.x.hedef = p.y.hedef = p.bas.hedef = 0; iste();
    if (cekti) {
      const yut = e => { e.preventDefault(); e.stopPropagation(); };
      addEventListener('click', yut, { capture: true, once: true });
      setTimeout(() => removeEventListener('click', yut, true));
    }
  };
  addEventListener('pointerup', birak); addEventListener('pointercancel', birak); addEventListener('blur', birak);
  addEventListener('dragstart', e => e.preventDefault());

  // Damla: üzerine gelinen siteye kayan mercek
  const siteler = paneller[1].el;
  const sec = e => {
    const a = e.target.closest('a');
    if (!a) return;
    const b = a.getBoundingClientRect(), hedef = { x: b.left + b.width / 2 - paneller[1].x.x, y: b.top + b.height / 2 - paneller[1].y.x, w: b.width / 2 + 5, h: b.height / 2 + 7 };
    for (const k in hedef) { damla[k].hedef = hedef[k]; if (damla.guc.x < .05) { damla[k].x = hedef[k]; damla[k].v = 0; } }
    damla.guc.hedef = 1; iste();
  };
  const sil = () => { damla.guc.hedef = 0; iste(); };
  siteler.addEventListener('pointerover', sec); siteler.addEventListener('focusin', sec);
  siteler.addEventListener('pointerleave', sil); siteler.addEventListener('focusout', sil);

  addEventListener('resize', yenile); addEventListener('scroll', yenile); addEventListener('zaman', yenile);
  const izle = new ResizeObserver(yenile);
  paneller.forEach(p => izle.observe(p.el));
  tuval.addEventListener('webglcontextlost', () => document.documentElement.classList.remove('gl'));
  duvar.onload = () => { document.documentElement.classList.add('gl'); ciz(performance.now()); };
  duvar.src = 'duvar.jpg';
}
