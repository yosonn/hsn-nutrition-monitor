'use strict';

// Locate a single dominant ingredient without imposing a crop location on the user.
// This check never labels a species. It can request a second outline/skin opinion.
function locate(heads, id, aspect = 1) {
  if (!Array.isArray(heads) || heads.length !== 3 || !Number.isFinite(aspect) ||
      aspect < 0.4 || aspect > 2.5) return null;
  const n = heads[0]?.best?.length ?? 0;
  const edge = Math.sqrt(n);
  if (edge < 8 || !Number.isInteger(edge) || heads.some(h => h.best?.length !== n)) return null;
  const mask = new Uint8Array(n);
  for (let i = 0; i < n; i++) {
    let votes = 0;
    for (const head of heads) {
      if (head.best[i] === id && (!head.prob || head.prob[i] > 0.16)) votes++;
    }
    if (votes >= 2) mask[i] = 1;
  }

  let main = [], total = 0;
  for (let i = 0; i < n; i++) {
    if (!mask[i]) continue;
    const component = [i];
    mask[i] = 0;
    for (let j = 0; j < component.length; j++) {
      const cell = component[j];
      const row = Math.floor(cell / edge), col = cell % edge;
      for (let y = Math.max(0, row - 1); y <= Math.min(edge - 1, row + 1); y++) {
        for (let x = Math.max(0, col - 1); x <= Math.min(edge - 1, col + 1); x++) {
          const k = y * edge + x;
          if (mask[k]) { component.push(k); mask[k] = 0; }
        }
      }
    }
    total += component.length;
    if (component.length > main.length) main = component;
  }
  const size = main.length;
  if (size < n * 0.04 || size < total * 0.75) return null;
  let l = edge, t = edge, b = 0, r = 0, sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0;
  for (const k of main) {
    const col = k % edge, y = Math.floor(k / edge), x = aspect * col;
    l = Math.min(l, col); t = Math.min(t, y); r = Math.max(r, col + 1); b = Math.max(b, y + 1);
    sx += x; sy += y; sxx += x*x; syy += y*y; sxy += x*y;
  }
  // Ratio of principal axes. Correct the square encoder input for the original
  // aspect ratio, including the finite area of each patch.
  const xx = sxx / size - (sx / size)**2 + aspect**2 / 12;
  const yy = syy / size - (sy / size)**2 + 1 / 12;
  const xy = sxy / size - sx * sy / (size * size);
  const diff = Math.hypot(xx - yy, 2 * xy);
  const ratio = Math.sqrt((xx + yy + diff) / (xx + yy - diff));
  const pad = 1.5;
  const x = Math.max(0, l - pad) / edge, y = Math.max(0, t - pad) / edge;
  const width = Math.min(edge, r + pad) / edge - x;
  const height = Math.min(edge, b + pad) / edge - y;
  return { ratio, share: size / n, box: [x, y, width, height] };
}

async function proteinRegion(heads, sharp, image, label) {
  if (!heads || heads.filter(h => h.stats?.[label]?.score > 0.7).length < 2) return null;
  const { width, height } = await sharp(Buffer.from(image, 'base64')).metadata();
  return locate(heads, label, width / height);
}

const fishRegion = (heads, sharp, image) => proteinRegion(heads, sharp, image, 54);
const poultryRegion = (heads, sharp, image) => proteinRegion(heads, sharp, image, 48);
module.exports = { locate, fishRegion, poultryRegion };
