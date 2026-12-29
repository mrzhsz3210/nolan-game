// Local diagram for the authoring studio. Only the supplied (already filtered) nodes exist here.
const W = 178, H = 96, DX = W + 32, DY = H + 48;
const clamp = (n, a, b) => Math.max(a, Math.min(b, n));
const mean = (row, fallback) => row.length ? row.reduce((s, p) => s + p.x, 0) / row.length : fallback;
const intersects = (a, b) => Math.abs(a.x - b.x) < W + 8 && Math.abs(a.y - b.y) < H + 8;
const bounds = points => {
  const x = Math.min(...points.map(p => p.x)), y = Math.min(...points.map(p => p.y));
  return { x, y, w: Math.max(...points.map(p => p.x)) + W - x, h: Math.max(...points.map(p => p.y)) + H - y };
};

// Compact a row while preserving the horizontal order of its parents. Adjacent cards
// that would overlap move together, each staying as close as possible to its anchor.
function space(row, anchors) {
  const spans = [];
  row.forEach((p, i) => {
    spans.push({ sum: anchors(p) - i * DX, count: 1 });
    while (spans.length > 1) {
      const [a, b] = spans.slice(-2);
      if (a.sum / a.count <= b.sum / b.count) break;
      a.sum += b.sum;
      a.count += b.count;
      spans.pop();
    }
  });
  let index = 0;
  for (const { sum, count } of spans) {
    for (let i = 0; i < count; i++) {
      row[index].x = Math.round(sum / count + index * DX);
      index++;
    }
  }
}

function arrange(points) {
  // A dated milestone may have no ordinary prerequisites. Place it alongside
  // contemporaries, without adding a fictitious edge or changing eligibility.
  const dated = points.filter(p => p.n.date && p.rank > 0);
  for (const p of points) {
    if (!p.n.date || p.parents.length || p.left) continue;
    const peers = p.children.flatMap(q => q.required).filter(q => q !== p && !q.ancestors.has(p));
    const prior = dated.filter(q => q.n.date < p.n.date && !q.ancestors.has(p)).concat(peers);
    p.rank = Math.max(0, ...prior.map(q => q.rank));
  }
  for (const p of points.slice().sort((a,b) => a.sequence - b.sequence)) {
    if (p.parents.length && !p.left) p.rank = Math.max(...p.parents.map(q => q.rank + 1));
  }
  // A single milestone can unlock dozens of unrelated branches. Stack groups
  // in bands to keep the overview legible without inventing intermediate nodes.
  for (const p of points) {
    if (p.children.length < 20) continue;
    const groups = new Map();
    for (const q of p.children) {
      if (!groups.has(q.n.branch)) groups.set(q.n.branch, []);
      groups.get(q.n.branch).push(q);
    }
    let band = 0, occupied = 0;
    for (const group of groups.values()) {
      if (occupied && occupied + group.length > 13) { band++; occupied = 0; }
      for (const q of group) {
        if (occupied >= 13) { band++; occupied = 0; }
        q.rank += 4 * band;
        occupied++;
      }
    }
  }
  for (const p of points.slice().sort((a,b) => a.sequence - b.sequence)) {
    if (p.parents.length && !p.left) p.rank = Math.max(p.rank, ...p.parents.map(q => q.rank + 1));
  }
  const ranks = [...new Set(points.map(p => p.rank))].sort((a,b) => a - b);
  for (const p of points) p.rank = ranks.indexOf(p.rank);
  const rows = [];
  for (const p of points) (rows[p.rank] ??= []).push(p);
  // Keep the longest chain near the middle of a large diagram. Otherwise each
  // fan of development choices pushes the next chapter farther out to one side.
  if (points.length > 18) {
    const backbone = [];
    let last = rows.at(-1).reduce((a, b) => a.order < b.order ? a : b);
    for (let rank = rows.length - 1; rank >= 0; rank--) {
      if (last) backbone[rank] = last;
      last = last?.parents.find(q => q.rank === rank - 1);
    }
    for (const [rank, row] of rows.entries()) {
      const main = backbone[rank];
      const anchor = p => mean(p.parents.filter(q => q.rank === rank - 1),
        mean(p.parents.filter(q => q.rank < rank), 0));
      row.sort((a, b) => anchor(a) - anchor(b) || a.order - b.order);
      if (main) {
        row.splice(row.indexOf(main), 1);
        row.splice(Math.floor(row.length / 2), 0, main);
      }
      row.forEach((p, i) => { p.x = (i - Math.floor(row.length / 2)) * DX; p.y = p.rank * DY; });
    }
    return;
  }
  for (const row of rows) {
    row.sort((a, b) => mean(a.parents, 0) - mean(b.parents, 0) || a.order - b.order);
    row.forEach((p, i) => { p.x = (i - (row.length - 1) / 2) * DX; p.y = p.rank * DY; });
    space(row, p => mean(p.parents, p.x));
  }
  for (let i = rows.length - 2; i >= 0; i--) space(rows[i], p => mean(p.children, p.x));
}

// Topological rank on the visible graph only. A cycle in an unfinished draft must
// remain editable, so show unresolved nodes together instead of recursing forever.
function layout(nodes, readonly, reference) {
  const dict = new Map();
  nodes.forEach((n, order) => dict.set(n.id, {
    n, order, sequence: Infinity, rank: 0, x: 0, y: 0, required: [], incoming: [], outgoing: [], parents: [], children: [], ancestors: new Set()
  }));
  const points = [...dict.values()], edges = [];
  for (const to of points) {
    const seen = new Set();
    for (const type of readonly ? ['all', 'any'] : ['all', 'any', 'altAll']) {
      for (const id of to.n[type] ?? []) {
        const from = dict.get(id);
        if (!from || from === to || seen.has(id)) continue;
        seen.add(id);
        const edge = { from, to, type };
        edges.push(edge);
        to.incoming.push(edge);
        from.outgoing.push(edge);
        if (type === 'all') to.required.push(from);
      }
    }
    to.left = to.incoming.length;
  }

  const ready = points.filter(p => p.left === 0);
  let sequence = 0;
  for (const p of ready) {
    p.sequence = sequence++;
    for (const q of p.required) {
      p.ancestors.add(q);
      for (const ancestor of q.ancestors) p.ancestors.add(ancestor);
    }
    const alternatives = p.incoming.filter(e => e.type === 'any').map(e => e.from);
    if (alternatives.length && alternatives.length === p.n.any.length) {
      p.common = [...alternatives[0].ancestors].filter(a => alternatives.every(q => q.ancestors.has(a)));
      for (const a of p.common) p.ancestors.add(a);
    }
    for (const { to } of p.outgoing) {
      to.rank = Math.max(to.rank, p.rank + 1);
      if (--to.left === 0) ready.push(to);
    }
  }
  for (const e of edges) {
    // Keep every direct prerequisite. Redundant links are revealed on selection.
    e.redundant = e.type === 'all' && (e.to.required.some(q => q.ancestors.has(e.from)) ||
      e.to.common?.includes(e.from));
    if (!e.redundant) {
      e.from.children.push(e.to);
      e.to.parents.push(e.from);
    }
  }

  // Independent pieces (including groups of standalone history entries) get their
  // own compact block, rather than one very wide, mostly empty first rank.
  const singles = [], blocks = [];
  for (const p of points) {
    if (p.placed) continue;
    if (!p.parents.length && !p.children.length) {
      singles.push(p);
      continue;
    }
    const block = [p];
    p.placed = true;
    for (const q of block) {
      for (const next of [...q.parents, ...q.children]) {
        if (!next.placed) { next.placed = true; block.push(next); }
      }
    }
    arrange(block);
    blocks.push(block);
  }
  if (singles.length) {
    const cols = Math.min(4, Math.ceil(Math.sqrt(singles.length * 1.25)));
    singles.forEach((p, i) => { p.x = (i % cols) * DX; p.y = Math.floor(i / cols) * DY; });
    blocks.push(singles);
  }
  blocks.sort((a, b) => b.length - a.length);
  let y = 0;
  const laneHeight = Math.max(4 * DY, Math.sqrt(points.length) * DY);
  let left = 0, width = 0;
  for (const block of blocks) {
    const b = bounds(block);
    if (y > 0 && y + b.h > laneHeight) { left += width + 84; width = y = 0; }
    const region = { x: left, y, w: b.w, h: b.h };
    for (const p of block) { p.x += left - b.x; p.y += y - b.y; p.region = region; }
    y += b.h + 80;
    width = Math.max(width, b.w);
  }

  // Save in the coordinate system of the widest view seen for this tree. When the
  // author isolates a branch, retain its relative adjustments on the compact view.
  // A player preview is independent of every author-only or hidden position.
  if (readonly) return { dict, points, edges };
  const tree = nodes[0]?.tree;
  if (tree && (reference.get(tree)?.size ?? 0) <= points.length) {
    reference.set(tree, new Map(points.map(p => [p.n.id, { x: p.x, y: p.y }])));
  }
  for (const p of points) {
    const global = reference.get(tree)?.get(p.n.id) ?? p;
    p.offsetX = global.x - p.x;
    p.offsetY = global.y - p.y;
  }
  const fixed = points.filter(p => Number.isFinite(p.n.x) && Number.isFinite(p.n.y));
  for (const p of fixed) {
    p.pinned = true;
    p.x = p.n.x - p.offsetX;
    p.y = p.n.y - p.offsetY;
  }
  if (fixed.length) {
    const placed = [...fixed];
    for (const p of points) {
      if (p.pinned) continue;
      while (placed.some(q => intersects(p, q))) p.x += DX;
      placed.push(p);
    }
  }
  return { dict, points, edges };
}

// Route skips through the nearest free vertical lane. All paths enter at the top
// even if an author drags a dependent above its prerequisite.
function wire({ from: a, to: b }, points) {
  const x = a.x + W / 2, y = a.y + H, u = b.x + W / 2, v = b.y - 5;
  const gap = v - y;
  if (gap >= 26 && gap < DY) {
    const mid = (y + v) / 2, r = Math.min(9, Math.abs(u - x) / 2, gap / 4);
    const dir = Math.sign(u - x);
    return `M${x} ${y} V${mid-r} q0 ${r} ${dir*r} ${r} H${u-dir*r} q${dir*r} 0 ${dir*r} ${r} V${v}`;
  }
  const out = y + 17, into = v - 17;
  const obs = points.filter(p => p.y < Math.max(out, into) && p.y + H > Math.min(out, into));
  const candidates = [x, u, (x + u) / 2, ...obs.flatMap(p => [p.x - 14, p.x + W + 14])];
  const anchor = a.children.length >= 20 ? x : u;
  const lane = candidates.sort((l, r) => Math.abs(l - anchor) - Math.abs(r - anchor))
    .find(px => obs.every(p => px < p.x - 4 || px > p.x + W + 4)) ?? u;
  return `M${x} ${y} V${out} H${lane} V${into} H${u} V${v}`;
}

function html(parent, tag, cls, text) {
  const element = document.createElement(tag);
  element.className = cls;
  if (text !== undefined) element.textContent = text;
  parent.append(element);
  return element;
}
function svg(parent, tag, attrs = {}) {
  const element = document.createElementNS('http://www.w3.org/2000/svg', tag);
  for (const [k, v] of Object.entries(attrs)) element.setAttribute(k, v);
  parent.append(element);
  return element;
}
const icons = {
  minus: 'M5 12H19', plus: 'M5 12H19 M12 5V19',
  fit: 'M9 4H4V9 M15 4H20V9 M4 15V20H9 M20 15V20H15',
  focus: 'M12 2V6 M12 18V22 M2 12H6 M18 12H22 M12 5A7 7 0 1 1 11.99 5 M12 10A2 2 0 1 1 11.99 10',
  connect: 'M3 3H9V9H3Z M15 15H21V21H15Z M6 9V15Q6 18 9 18H14',
  branch: 'M5 18V6 M5 12H12Q17 12 17 7 M5 4A2 2 0 1 1 4.99 4 M5 16A2 2 0 1 1 4.99 16 M17 3A2 2 0 1 1 16.99 3',
  pin: 'M8 4H16 M9 4V10L5 15H19L15 10V4 M12 15V21'
};
function icon(parent, name, size = 17) {
  const el = svg(parent, 'svg', { viewBox: '0 0 24 24', width: size, height: size, 'aria-hidden': true });
  svg(el, 'path', { d: icons[name], fill: 'none', stroke: 'currentColor',
    'stroke-width': 1.7, 'stroke-linecap': 'round', 'stroke-linejoin': 'round' });
}
function button(parent, label, hint, glyph, click) {
  const el = html(parent, 'button', 'fg-tool');
  el.type = 'button';
  el.title = hint;
  el.setAttribute('aria-label', hint);
  if (glyph) icon(el, glyph);
  if (label) html(el, 'span', '', label);
  el.onclick = click;
  return el;
}
const nodePosition = p => { p.card.style.transform = `translate(${p.x}px,${p.y}px)`; };
const edgeColor = { all: '#968d7f', any: '#50716c', altAll: '#866334', active: '#962e31' };

class Diagram {
  constructor(host) {
    this.host = host;
    this.reference = new Map();
    this.frame = html(host, 'div', 'fg-frame');
    this.frame.tabIndex = 0;
    this.frame.setAttribute('role', 'region');
    this.frame.setAttribute('aria-label', '国策树。方向键平移，增减键缩放，零键总览，一键定位所选');
    this.paper = html(this.frame, 'div', 'fg-paper');
    this.legend = html(this.frame, 'div', 'fg-legend');
    this.tip = html(this.frame, 'div', 'fg-tip');
    this.tip.setAttribute('role', 'status');
    this.bar = html(this.frame, 'div', 'fg-bar');
    button(this.bar, '', '缩小 (−)', 'minus', () => this.zoom(1 / 1.24));
    this.scaleButton = button(this.bar, '100%', '恢复到 100%', '', () => this.zoom(1 / this.scale));
    this.scaleButton.classList.add('fg-percent');
    button(this.bar, '', '放大 (+)', 'plus', () => this.zoom(1.24));
    button(this.bar, '全图', '适应画布 (0)', 'fit', () => this.fit());
    this.locate = button(this.bar, '定位', '定位所选 (1)', 'focus', () => this.center(this.dict.get(this.data.selected)));
    this.pen = button(this.bar, '连线', '添加必需前置。依次点选前置和目标，Esc 取消', 'connect', () => this.linking(!this.linkingNow));
    this.map = html(this.frame, 'canvas', 'fg-map');
    this.map.title = '拖动总览图定位';
    this.map.width = 264;
    this.map.height = 176;
    this.frame.addEventListener('wheel', e => {
      e.preventDefault();
      const rect = this.frame.getBoundingClientRect();
      this.zoom(Math.exp(-clamp(e.deltaY * (e.deltaMode ? 16 : 1), -200, 200) * .0018),
        e.clientX - rect.left, e.clientY - rect.top);
    }, { passive: false });
    this.frame.onkeydown = e => this.keyboard(e);
    this.frame.onpointerdown = e => this.start(e);
    this.frame.onpointermove = e => this.track(e);
    this.frame.onpointerup = e => this.finish(e, false);
    this.frame.onpointercancel = e => this.finish(e, true);
    this.frame.onlostpointercapture = e => this.finish(e, true);
    this.frame.onclick = e => {
      const p = this.dict.get(e.target.closest('.fg-card')?.dataset.id);
      if (!p || this.suppressClick) return;
      if (!this.linkingNow) {
        // Selection can rebuild the card between two clicks. Compare node IDs
        // rather than relying on the same DOM element to receive dblclick.
        const prev = this.lastClick;
        if (e.detail && prev?.id === p.n.id && e.timeStamp - prev.time < 440 &&
            Math.hypot(prev.x - e.clientX, prev.y - e.clientY) < 8) {
          this.lastClick = null;
          this.center(p);
          return;
        }
        this.lastClick = { id: p.n.id, time: e.timeStamp, x: e.clientX, y: e.clientY };
        this.data.select(p.n.id);
      }
      else if (!this.origin) this.linking(true, p);
      else if (this.origin !== p) {
        const from = this.origin.n.id;
        this.linking(false);
        this.data.connect(from, p.n.id);
      } else this.linking(true);
    };
    this.observer = new ResizeObserver(() => {
      if (this.width > 0 && this.height > 0 && this.points?.length) {
        if (this.overview) this.fit();
        else if (this.pendingFocus) this.center(this.pendingFocus);
        else this.render();
      }
    });
    this.observer.observe(this.frame);
  }
  get width() { return this.frame.clientWidth; }
  get height() { return this.frame.clientHeight; }

  card(p) {
    const { states, selected, readonly } = this.data, n = p.n;
    const state = Object.hasOwn(states ?? {}, n.id) ? states[n.id] : '';
    const card = p.card = html(this.paper, 'button', 'fg-card');
    card.type = 'button';
    card.dataset.id = n.id;
    card.dataset.state = state;
    card.setAttribute('aria-pressed', n.id === selected ? 'true' : 'false');
    card.title = [n.title, n.branch, state, readonly ? '' : '拖动调整位置，双击定位'].filter(Boolean).join(' · ');
    const head = html(card, 'span', 'fg-head');
    if (!readonly) html(head, 'span', 'fg-id', n.id);
    html(head, 'span', 'fg-group', n.branch);
    if (!readonly && p.pinned) icon(head, 'pin', 13);
    html(card, 'span', 'fg-name', n.title || '未命名');
    const foot = html(card, 'span', 'fg-foot');
    html(foot, 'span', 'fg-kind', n.kind);
    if (!readonly && n.days > 0) html(foot, 'span', 'fg-days', n.days + ' 日');
    if (!readonly && n.groups?.length) icon(foot, 'branch', 14);
    if (state) html(foot, 'span', 'fg-state', state);
    card.onpointerenter = () => { if (!this.gesture) this.light(p); };
    card.onpointerleave = () => { if (!this.gesture) this.light(); };
    card.onfocus = () => {
      if (!card.matches(':focus-visible')) return;
      const dx = p.x * this.scale + this.x, dy = p.y * this.scale + this.y;
      if (dx < 0 || dy < 0 || dx + W * this.scale > this.width || dy + H * this.scale > this.height - 60) this.center(p);
      this.light(p);
    };
    card.onblur = () => this.light();
    nodePosition(p);
  }

  update(data) {
    const changed = !this.data || this.data.key !== data.key || this.data.readonly !== data.readonly;
    this.data = { ...data };
    this.frame.classList.toggle('fg-readonly', !!data.readonly);
    this.pen.hidden = !!data.readonly;
    const active = this.frame.querySelector('.fg-card:focus-visible')?.dataset.id;
    this.gesture = null;
    this.frame.classList.remove('fg-dragging');
    this.paper.replaceChildren();
    this.legend.replaceChildren();
    this.linking(false);
    Object.assign(this, layout(data.nodes, data.readonly, this.reference));
    const target = this.dict.get(data.selected);
    this.locate.disabled = !target;
    this.bar.hidden = !this.points.length;
    this.map.hidden = true;
    if (!this.points.length) {
      this.frame.classList.add('fg-empty');
      return;
    }
    this.frame.classList.remove('fg-empty');
    this.box = bounds(this.points);
    const lines = svg(this.paper, 'svg', { class: 'fg-lines', width: 1, height: 1, 'aria-hidden': true });
    const defs = svg(lines, 'defs');
    for (const [type, fill] of Object.entries(edgeColor)) {
      const mark = svg(defs, 'marker', { id: 'fg-arrow-' + type, markerWidth: 8, markerHeight: 8,
        refX: 3, refY: 4, orient: 'auto', markerUnits: 'userSpaceOnUse' });
      svg(mark, 'path', { d: 'M0 0L8 4L0 8Z', fill });
    }
    for (const [type, label] of [['all', '必需'], ['any', '任选'], ['altAll', '地下分支']]) {
      if (this.edges.some(e => e.type === type)) html(this.legend, 'span', 'fg-' + type, label);
    }
    if (this.edges.some(e => e.redundant)) {
      html(this.legend, 'span', 'fg-compact', '选中查看全部前置');
    }
    for (const e of this.edges) {
      e.path = svg(lines, 'path', { d: wire(e, this.points), stroke: edgeColor[e.type], class: 'fg-' + e.type });
    }
    for (const p of this.points) this.card(p);
    this.light();
    if (changed || !this.scale) {
      this.scale = .93;
      if (target || !this.canFit()) this.center(target ?? this.points[0], true);
      else this.fit();
    } else if (data.focus && target) this.center(target);
    else if (this.overview) this.fit();
    else this.render();
    if (active && !data.focus) this.dict.get(active)?.card.focus({ preventScroll: true });
  }

  light(hover) {
    const current = this.origin ?? hover ?? this.dict.get(this.data.selected);
    const near = new Set();
    for (const e of this.edges ?? []) {
      const on = current === e.to || (!e.redundant && current === e.from);
      e.path.style.display = e.redundant && !on ? 'none' : '';
      e.path.classList.toggle('fg-on', on);
      e.path.setAttribute('marker-end', 'url(#fg-arrow-' + (on ? 'active' : e.type) + ')');
      if (on) { near.add(e.from); near.add(e.to); }
    }
    for (const p of this.points ?? []) {
      p.card.classList.toggle('fg-neighbor', near.has(p) && current !== p);
      p.card.classList.toggle('fg-origin', this.origin === p);
    }
  }

  linking(enable, origin) {
    if (enable && this.data.readonly) return;
    this.origin = origin;
    this.linkingNow = enable;
    this.pen.setAttribute('aria-pressed', String(enable));
    this.frame.classList.toggle('fg-linking', enable);
    this.tip.textContent = enable ? (origin ? '已选「' + origin.n.title + '」，点击后续节点' : '先点击前置节点，再点击后续节点') + '　Esc 取消' : '';
    if (this.points) this.light();
  }

  canFit() {
    return Math.min((this.width - 54) / this.box.w, (this.height - 122) / this.box.h) >= .72;
  }
  fit() {
    this.overview = true;
    this.pendingFocus = null;
    this.scale = clamp(Math.min((this.width - 54) / this.box.w, (this.height - 122) / this.box.h), .001, 1.12);
    this.x = (this.width - this.box.w * this.scale) / 2 - this.box.x * this.scale;
    this.y = (this.height - this.box.h * this.scale) / 2 - this.box.y * this.scale - 9;
    this.render();
  }
  center(p, first = false) {
    if (!p) return;
    this.overview = false;
    this.pendingFocus = this.width && this.height ? null : p;
    this.scale = clamp(this.scale, .85, 1.25);
    const { x, y, w, h } = p.pinned ? this.box : p.region, z = this.scale;
    const pad = Math.min(52, this.width / 6);
    this.x = this.width / 2 - (p.x + W / 2) * z;
    this.y = (this.height - 24) / 2 - (p.y + H / 2) * z;
    // At the edges use the otherwise empty space to show more related work.
    if (first) {
      this.x = w * z < this.width - 2 * pad ? (this.width - w * z) / 2 - x * z :
        clamp(this.x, this.width - pad - (x + w) * z, pad - x * z);
      this.y = h * z < this.height - 122 ? (this.height - h * z) / 2 - y * z - 9 :
        clamp(this.y, this.height - 84 - (y + h) * z, 59 - y * z);
    }
    this.render();
  }
  zoom(factor, x = this.width / 2, y = this.height / 2) {
    if (!this.points.length) return;
    this.overview = false;
    const old = this.scale;
    this.scale = clamp(old * factor, Math.min(.08, old), 2);
    this.x = x - (x - this.x) * this.scale / old;
    this.y = y - (y - this.y) * this.scale / old;
    this.render();
  }
  render() {
    const z = this.scale;
    this.paper.style.transform = `translate(${this.x}px,${this.y}px) scale(${z})`;
    const grid = z < .3 ? 18 : z < .55 ? 48 * z : 24 * z;
    this.frame.style.backgroundSize = `${grid}px ${grid}px`;
    this.frame.style.backgroundPosition = `${this.x}px ${this.y}px`;
    this.scaleButton.firstChild.textContent = Math.round(z * 100) + '%';
    this.frame.classList.toggle('fg-small', z < .42);
    this.minimap();
  }

  minimap() {
    const b = this.box;
    this.map.hidden = this.overview || this.width < 510 || this.height < 310 || !this.points.length ||
      (b.w * this.scale < this.width && b.h * this.scale < this.height);
    if (this.map.hidden) return;
    const ctx = this.map.getContext('2d'), { width: w, height: h } = this.map;
    const k = Math.min((w - 16) / b.w, (h - 16) / b.h);
    const x = (w - b.w * k) / 2 - b.x * k, y = (h - b.h * k) / 2 - b.y * k;
    this.mapBounds = { x, y, k };
    ctx.clearRect(0, 0, w, h);
    ctx.fillStyle = '#b7afa0';
    for (const p of this.points) ctx.fillRect(x + p.x * k, y + p.y * k, W * k, H * k);
    const selected = this.dict.get(this.data.selected);
    ctx.fillStyle = '#962e31';
    if (selected) ctx.fillRect(x + selected.x * k, y + selected.y * k, W * k, H * k);
    const rect = [x - this.x / this.scale * k, y - this.y / this.scale * k,
      this.width / this.scale * k, this.height / this.scale * k];
    ctx.lineWidth = 2.5;
    ctx.strokeStyle = '#962e31';
    ctx.fillStyle = 'rgba(150,46,49,.09)';
    ctx.fillRect(...rect);
    ctx.strokeRect(...rect);
  }

  start(e) {
    if (!this.points.length || e.button > 1 || this.gesture || e.target.closest('.fg-bar')) return;
    this.suppressClick = false;
    const p = this.dict.get(e.target.closest('.fg-card')?.dataset.id);
    const drag = p && !this.data.readonly && !this.linkingNow && e.button === 0 && !e.shiftKey;
    const map = e.target === this.map;
    const el = map ? this.map : p?.card ?? this.frame;
    if (!p) this.frame.focus({ preventScroll: true });
    this.gesture = {
      id: e.pointerId, startX: e.clientX, startY: e.clientY, map, el, p: drag ? p : null,
      x: drag ? p.x : this.x, y: drag ? p.y : this.y
    };
    el.setPointerCapture(e.pointerId);
    if (map) this.track(e);
  }
  track(e) {
    const g = this.gesture;
    if (!g || g.id !== e.pointerId) return;
    const dx = e.clientX - g.startX, dy = e.clientY - g.startY;
    if (!g.map && !g.moved && Math.hypot(dx, dy) < 5) return;
    g.moved = true;
    this.overview = false;
    this.frame.classList.add('fg-dragging');
    if (g.map) {
      const r = this.map.getBoundingClientRect(), { x, y, k } = this.mapBounds;
      this.x = this.width / 2 - ((e.clientX - r.left) * this.map.width / r.width - x) / k * this.scale;
      this.y = this.height / 2 - ((e.clientY - r.top) * this.map.height / r.height - y) / k * this.scale;
      this.render();
    } else if (g.p) {
      const p = g.p;
      p.card.classList.add('fg-moving');
      p.x = Math.round(g.x + dx / this.scale);
      p.y = Math.round(g.y + dy / this.scale);
      this.reposition(p);
    } else {
      this.x = g.x + dx;
      this.y = g.y + dy;
      this.render();
    }
  }
  reposition(p) {
    nodePosition(p);
    for (const e of [...p.incoming, ...p.outgoing]) {
      if (e.path.style.display !== 'none') e.path.setAttribute('d', wire(e, this.points));
    }
  }
  finish(e, cancel) {
    const g = this.gesture;
    if (!g || g.id !== e.pointerId) return;
    this.gesture = null;
    if (g.el.hasPointerCapture(g.id)) g.el.releasePointerCapture(g.id);
    if (!g.moved) return;
    this.suppressClick = true;
    setTimeout(() => { this.suppressClick = false; }, 0);
    this.frame.classList.remove('fg-dragging');
    if (!g.p) return;
    g.p.card.classList.remove('fg-moving');
    if (cancel) {
      g.p.x = g.x;
      g.p.y = g.y;
      this.reposition(g.p);
    } else {
      this.box = bounds(this.points);
      this.data.move(g.p.n.id, g.p.x + g.p.offsetX, g.p.y + g.p.offsetY);
    }
  }

  keyboard(e) {
    if (e.metaKey || e.ctrlKey || e.altKey || !this.points.length) return;
    const actions = {
      '0': () => this.fit(), '1': () => this.center(this.dict.get(this.data.selected)),
      '+': () => this.zoom(1.2), '=': () => this.zoom(1.2), '-': () => this.zoom(1/1.2),
      Escape: () => {
        if (this.gesture) this.finish({ pointerId: this.gesture.id }, true);
        this.linking(false);
      }
    };
    const arrow = { ArrowLeft: [90, 0], ArrowRight: [-90, 0], ArrowUp: [0, 90], ArrowDown: [0, -90] };
    if (Object.hasOwn(arrow, e.key)) {
      this.overview = false;
      this.x += arrow[e.key][0];
      this.y += arrow[e.key][1];
      this.render();
    } else if (Object.hasOwn(actions, e.key)) actions[e.key]();
    else return;
    e.preventDefault();
    e.stopPropagation();
  }
}

let diagram;
export function draw(data) {
  const host = document.getElementById('graph');
  if (!host) return;
  if (!diagram || host !== diagram.host || diagram.frame.parentNode !== host) {
    diagram?.observer.disconnect();
    host.replaceChildren();
    diagram = new Diagram(host);
  }
  diagram.update(data);
}
