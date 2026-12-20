(function () {
  'use strict';

  // ============================================================
  // 基础工具
  // ============================================================
  const viewEl = document.getElementById('view');
  const modalRoot = document.getElementById('modal-root');
  const toastRoot = document.getElementById('toast-root');

  const $ = (sel, root = document) => root.querySelector(sel);
  const $$ = (sel, root = document) => Array.from(root.querySelectorAll(sel));

  function esc(value) {
    return String(value ?? '').replace(/[&<>"']/g, ch => ({
      '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[ch]));
  }

  function pretty(value) {
    try {
      return typeof value === 'string' ? JSON.stringify(JSON.parse(value), null, 2) : JSON.stringify(value, null, 2);
    } catch {
      return String(value ?? '');
    }
  }

  function hlJson(value) {
    const raw = typeof value === 'string' ? value : JSON.stringify(value, null, 2);
    const safe = esc(raw);
    return safe.replace(/(&quot;(?:\\.|[^&]|&(?!quot;))*?&quot;)(\s*:)?|\b(true|false|null)\b|-?\b\d+(?:\.\d+)?(?:[eE][+\-]?\d+)?\b/g, (m, str, colon, kw) => {
      if (str) return `<span class="${colon ? 'jk' : 'js'}">${str}</span>${colon || ''}`;
      if (kw) return `<span class="jk">${kw}</span>`;
      return `<span class="jn">${m}</span>`;
    });
  }

  function fmtNum(n) {
    const num = Number(n);
    return Number.isFinite(num) ? num.toLocaleString('zh-CN', { maximumFractionDigits: 2 }) : esc(n);
  }

  function fmtMoney(n) {
    return '¥' + fmtNum(n);
  }

  function fmtTime(v) {
    if (!v) return '—';
    return String(v).replace('T', ' ').replace(/\.\d+$/, '').slice(0, 16);
  }

  function copyBtn(text, label = '复制') {
    return `<button type="button" class="copy-btn" data-copy="${esc(text)}">${esc(label)}</button>`;
  }

  function codeBlock(opts) {
    const { content, language = '', title = '', copyText = null, wrap = false, highlight = false } = opts;
    const rawText = copyText ?? content;
    return `
      <div class="code-wrap">
        <div class="code-head">
          <span>${esc(title || language || 'code')}</span>
          ${copyBtn(rawText)}
        </div>
        <pre class="code-block ${esc(language)} ${wrap ? 'wrap' : ''}">${highlight ? hlJson(content) : esc(content)}</pre>
      </div>`;
  }

  function toast(message, type = 'ok', ms = 3200) {
    const el = document.createElement('div');
    el.className = `toast ${type}`;
    el.innerHTML = `<span class="t-dot"></span><span>${esc(message)}</span>`;
    toastRoot.appendChild(el);
    setTimeout(() => {
      el.classList.add('out');
      setTimeout(() => el.remove(), 240);
    }, ms);
  }

  async function copyToClipboard(text, btn) {
    let ok = false;
    try {
      await navigator.clipboard.writeText(text);
      ok = true;
    } catch {
      try {
        const ta = document.createElement('textarea');
        ta.value = text;
        ta.style.position = 'fixed';
        ta.style.opacity = '0';
        document.body.appendChild(ta);
        ta.select();
        ok = document.execCommand('copy');
        ta.remove();
      } catch { ok = false; }
    }
    if (btn) {
      const old = btn.textContent;
      btn.textContent = ok ? '已复制' : '复制失败';
      btn.classList.toggle('done', ok);
      setTimeout(() => { btn.textContent = old; btn.classList.remove('done'); }, 1300);
    }
    return ok;
  }

  async function api(path, options = {}) {
    const init = { method: options.method || 'GET', headers: {} };
    if (options.body !== undefined) {
      init.headers['Content-Type'] = 'application/json';
      init.body = typeof options.body === 'string' ? options.body : JSON.stringify(options.body);
    }
    const res = await fetch(path, init);
    const text = await res.text();
    let data = null;
    try { data = text ? JSON.parse(text) : null; } catch { data = null; }
    if (!res.ok) {
      const msg = data?.error || data?.Error || data?.message || `HTTP ${res.status}`;
      throw new Error(msg);
    }
    return data;
  }

  function rerender(route, fn) {
    if (state.route !== route) return;
    const y = window.scrollY;
    fn();
    window.scrollTo({ top: y, behavior: 'instant' });
  }

  // ============================================================
  // 全局状态
  // ============================================================
  const STATUS_ORDER = ['Pending', 'Paid', 'Shipped', 'Completed', 'Cancelled'];
  const STATUS_CLASS = {
    Pending: 'st-pending', Paid: 'st-paid', Shipped: 'st-shipped',
    Completed: 'st-completed', Cancelled: 'st-cancelled'
  };
  const STATUS_NEXT = { Pending: 'Paid', Paid: 'Shipped', Shipped: 'Completed' };

  const TOOL_GROUPS = [
    { key: 'metadata', label: '元数据发现' },
    { key: 'validate', label: 'Expr 校验' },
    { key: 'query', label: '数据读取' },
    { key: 'write', label: '写入工具' },
    { key: 'service', label: '服务调用' },
    { key: 'custom', label: '自定义扩展' }
  ];

  const TOOL_INFO = {
    liteorm_list_entities: { group: 'metadata', kind: 'read', badge: 'READ', glyph: 'LE' },
    liteorm_describe_entity: { group: 'metadata', kind: 'read', badge: 'READ', glyph: 'DE' },
    liteorm_describe_entity_relations: { group: 'metadata', kind: 'read', badge: 'READ', glyph: 'DR' },
    liteorm_list_services: { group: 'metadata', kind: 'read', badge: 'READ', glyph: 'LS' },
    liteorm_describe_service: { group: 'metadata', kind: 'read', badge: 'READ', glyph: 'DS' },
    liteorm_validate_expr: { group: 'validate', kind: 'read', badge: 'CHECK', glyph: 'VE' },
    liteorm_query: { group: 'query', kind: 'read', badge: 'READ', glyph: 'Q' },
    liteorm_query_dynamic: { group: 'query', kind: 'read', badge: 'READ', glyph: 'QD' },
    liteorm_count: { group: 'query', kind: 'read', badge: 'READ', glyph: 'CN' },
    liteorm_get: { group: 'query', kind: 'read', badge: 'READ', glyph: 'G' },
    liteorm_insert: { group: 'write', kind: 'write', badge: 'WRITE', glyph: 'IN' },
    liteorm_update: { group: 'write', kind: 'write', badge: 'WRITE', glyph: 'UP' },
    liteorm_delete: { group: 'write', kind: 'write', badge: 'WRITE', glyph: 'DL' },
    liteorm_update_where: { group: 'write', kind: 'write', badge: 'WRITE', glyph: 'UW' },
    liteorm_service_invoke: { group: 'service', kind: 'service', badge: 'SERVICE', glyph: 'SI' }
  };

  const state = {
    route: 'mcp',
    status: null,
    catalog: null,
    catalogError: null,
    examples: null,
    toolArgs: {},
    selectedTool: 'liteorm_query',
    resultTab: 'result',
    lastRpc: null,
    mcpLog: [],
    policyBusy: false,
    catalogBusy: false,
    activeResource: null,
    resourceOutput: null,
    resourceLoading: false,
    resourceError: null,
    authResult: null,
    rpcSeq: 100,
    data: {
      overview: null,
      overviewLoading: false,
      tab: 'orders',
      orders: { keyword: '', status: '', skip: 0, take: 10, total: 0, items: [], sql: [], loading: false, loaded: false, error: null },
      users: { keyword: '', total: 0, items: [], sql: [], loading: false, loaded: false, error: null },
      sales: { month: '', total: 0, items: [], sql: [], loading: false, loaded: false, error: null }
    },
    labs: {
      list: [],
      metaLoaded: false,
      selected: null,
      results: {},
      loadingKey: null
    }
  };

  function availableTools() {
    const tools = state.catalog?.tools?.tools || [];
    return Array.isArray(tools) ? tools : [];
  }

  function toolInfo(name) {
    if (TOOL_INFO[name]) return TOOL_INFO[name];
    return { group: 'custom', kind: 'custom', badge: 'CUSTOM', glyph: 'CX' };
  }

  function updateChrome() {
    const policy = state.status?.policy;
    const sidePolicy = document.getElementById('side-policy');
    const topPolicy = document.getElementById('top-policy-chip');
    if (sidePolicy) sidePolicy.textContent = policy ? policy.label : '--';
    if (topPolicy) {
      topPolicy.textContent = policy ? `ToolFilter · ${policy.label}` : 'ToolFilter · --';
      topPolicy.className = 'top-chip policy-chip';
      if (policy?.mode === 'ReadOnly') topPolicy.classList.add('info');
      else if (policy?.mode === 'ReadWrite') topPolicy.classList.add('warn');
    }
    const sideServer = document.getElementById('side-server');
    if (sideServer && state.status) sideServer.textContent = state.status.serverName;
  }

  // ============================================================
  // 路由
  // ============================================================
  function parseRoute() {
    const r = location.hash.replace(/^#\/?/, '').split('?')[0];
    return ['mcp', 'data', 'labs', 'guide'].includes(r) ? r : 'mcp';
  }

  const ROUTE_TITLES = { mcp: 'MCP 工作台', data: '数据浏览器', labs: '特性实验室', guide: '接入指南' };

  function syncNav() {
    $$('.nav-item').forEach(a => a.classList.toggle('active', a.dataset.route === state.route));
    const crumb = document.getElementById('crumb-current');
    if (crumb) crumb.textContent = ROUTE_TITLES[state.route];
  }

  function onRoute() {
    state.route = parseRoute();
    syncNav();
    renderRoute();
  }

  function renderRoute() {
    if (state.route === 'mcp') {
      ensureSelectedTool();
      renderMcpView();
    } else if (state.route === 'data') {
      renderDataView();
      ensureDataLoaded();
    } else if (state.route === 'labs') {
      renderLabsView();
      ensureLabsLoaded();
    } else {
      renderGuideView();
    }
  }

  function navigateToMcpWithTool(toolName, args) {
    state.selectedTool = toolName;
    state.toolArgs[toolName] = pretty(args);
    state.resultTab = 'result';
    location.hash = '#/mcp';
    if (state.route === 'mcp') {
      ensureSelectedTool();
      renderMcpView();
    }
    toast(`已在 MCP 工作台填入 ${toolName} 参数`, 'ok');
  }

  // ============================================================
  // MCP 工作台
  // ============================================================
  function resetDraftsFromExamples() {
    const ex = state.examples?.examples || {};
    Object.keys(ex).forEach(k => { state.toolArgs[k] = pretty(ex[k]); });
  }

  function ensureSelectedTool() {
    const tools = availableTools();
    if (!tools.length) return;
    const names = tools.map(t => t.name);
    if (!names.includes(state.selectedTool)) {
      if (names.includes('liteorm_query')) state.selectedTool = 'liteorm_query';
      else state.selectedTool = names[0];
    }
  }

  function parseDraftArgs(name) {
    const raw = state.toolArgs[name] ?? '{}';
    try {
      const value = JSON.parse(raw);
      if (value === null || typeof value !== 'object' || Array.isArray(value)) {
        return { ok: false, error: 'arguments 必须是 JSON 对象，例如 { "entity": "Order" }' };
      }
      return { ok: true, value, raw };
    } catch (e) {
      return { ok: false, error: `JSON 语法错误：${e.message}` };
    }
  }

  function analyzeRpc(res) {
    if (!res) return { ok: false, title: '调用失败', message: '未收到响应' };
    if (res.statusCode !== 200) {
      let msg = res.rawBody || `HTTP ${res.statusCode}`;
      try {
        const parsed = JSON.parse(res.rawBody);
        msg = parsed.Error || parsed.error?.message || parsed.error || msg;
      } catch { /* ignore */ }
      if (!msg && res.json?.error?.message) msg = res.json.error.message;
      return {
        ok: false, kind: 'http', title: `HTTP ${res.statusCode}`,
        code: res.statusCode === 401 ? 'unauthorized' : `http_${res.statusCode}`,
        message: msg,
        hint: res.statusCode === 401
          ? '未携带或携带了无效的 API Key / Bearer 票据，MCP 端点已启用鉴权。'
          : null
      };
    }
    const json = res.json;
    if (!json) return { ok: false, kind: 'protocol', title: '无法解析 MCP 响应', message: res.rawBody || '空响应' };
    if (json.error) {
      return {
        ok: false, kind: 'rpc', title: 'JSON-RPC 错误',
        code: json.error.code, message: json.error.message,
        hint: '协议级错误：例如工具被 ToolFilter 隐藏或方法参数不符合 MCP 规范。'
      };
    }
    const result = json.result;
    if (!result) return { ok: false, kind: 'protocol', title: '空 result', message: pretty(json) };
    if (result.isError) {
      const sc = result.structuredContent || {};
      const text = result.content?.[0]?.text || sc.message || '工具执行失败';
      return {
        ok: false, kind: 'tool', title: '工具执行错误',
        code: sc.errorCode || 'tool_error',
        message: sc.message || text,
        hint: sc.hint || null,
        field: sc.field || null,
        structured: Object.keys(sc).length ? sc : null
      };
    }
    let data = result.structuredContent;
    if (data === undefined && result.content?.[0]?.text) {
      const txt = result.content[0].text;
      try { data = JSON.parse(txt); } catch { data = txt; }
    }
    return { ok: true, data, rawResult: result };
  }

  async function runToolCall(toolName, args, anonymous = false) {
    const id = ++state.rpcSeq;
    const payload = { jsonrpc: '2.0', id, method: 'tools/call', params: { name: toolName, arguments: args } };
    try {
      const res = await api('/api/mcp/rpc', { method: 'POST', body: { payload, anonymous } });
      const analysis = analyzeRpc(res);
      const entry = { id, tool: toolName, args: JSON.parse(JSON.stringify(args)), anonymous, at: new Date(), res, analysis };
      state.lastRpc = entry;
      state.mcpLog.unshift(entry);
      state.mcpLog = state.mcpLog.slice(0, 12);
      state.resultTab = anonymous ? 'protocol' : 'result';
      return entry;
    } catch (e) {
      const res = {
        statusCode: 0, contentType: '', elapsedMs: 0, totalElapsedMs: 0,
        requestJson: JSON.stringify(payload), rawBody: String(e.message || e), json: null, authSent: !anonymous,
        handshake: null
      };
      const analysis = { ok: false, kind: 'network', title: '请求失败', message: String(e.message || e) };
      const entry = { id, tool: toolName, args: JSON.parse(JSON.stringify(args)), anonymous, at: new Date(), res, analysis };
      state.lastRpc = entry;
      state.mcpLog.unshift(entry);
      state.mcpLog = state.mcpLog.slice(0, 12);
      return entry;
    }
  }

  async function executeSelectedTool(anonymous = false) {
    const name = state.selectedTool;
    const draft = parseDraftArgs(name);
    if (!draft.ok) {
      toast(draft.error, 'err');
      const editor = document.getElementById('args-editor');
      if (editor) editor.classList.add('invalid');
      return;
    }
    const btn = document.getElementById('btn-run-tool');
    const old = btn ? btn.innerHTML : '';
    if (btn) {
      btn.disabled = true;
      btn.innerHTML = '<span class="spinner"></span>执行中…';
    }
    const entry = await runToolCall(name, draft.value, anonymous);
    if (anonymous) {
      toast(entry.res.statusCode === 401 ? '匿名请求被拒绝：HTTP 401' : `匿名调用返回 HTTP ${entry.res.statusCode}`, entry.res.statusCode === 401 ? 'ok' : 'err');
    } else if (!entry.analysis.ok) {
      toast(`${entry.analysis.title}：${entry.analysis.message || entry.analysis.code || ''}`.slice(0, 160), 'err');
    } else {
      toast(`${name} 执行成功 · ${Math.round(entry.res.totalElapsedMs || entry.res.elapsedMs || 0)} ms`, 'ok');
    }
    if (state.route === 'mcp') {
      rerender('mcp', renderMcpView);
    } else if (btn) {
      btn.disabled = false;
      btn.innerHTML = old;
    }
  }

  async function loadCatalog() {
    try {
      const catalog = await api('/api/mcp/catalog');
      if (catalog?.error) {
        state.catalogError = catalog.error;
      } else {
        state.catalog = catalog;
        state.catalogError = null;
      }
    } catch (e) {
      state.catalogError = String(e.message || e);
    }
  }

  async function changePolicy(mode) {
    if (state.policyBusy || state.status?.policy?.mode === mode) return;
    state.policyBusy = true;
    try {
      const policy = await api('/api/mcp/policy', { method: 'PUT', body: { mode } });
      state.status.policy = policy;
      await loadCatalog();
      ensureSelectedTool();
      updateChrome();
      const names = availableTools().map(t => t.name);
      toast(`ToolFilter 已切换为「${policy.label}」· 当前暴露 ${names.length} 个工具`, 'ok');
    } catch (e) {
      toast(`切换策略失败：${e.message}`, 'err');
    } finally {
      state.policyBusy = false;
      if (state.route === 'mcp') rerender('mcp', renderMcpView);
    }
  }

  async function readResource(uri, silent = false) {
    state.activeResource = uri;
    state.resourceError = null;
    if (!silent) {
      state.resourceLoading = true;
      rerender('mcp', renderMcpView);
    }
    try {
      const payload = { jsonrpc: '2.0', id: ++state.rpcSeq, method: 'resources/read', params: { uri } };
      const res = await api('/api/mcp/rpc', { method: 'POST', body: { payload } });
      state.resourceOutput = { uri, res, analysis: analyzeRpc(res), at: new Date() };
      state.mcpLog.unshift({ id: payload.id, tool: 'resources/read', args: { uri }, anonymous: false, at: new Date(), res, analysis: state.resourceOutput.analysis, isResource: true });
      state.mcpLog = state.mcpLog.slice(0, 12);
    } catch (e) {
      state.resourceError = String(e.message || e);
    } finally {
      state.resourceLoading = false;
      if (state.route === 'mcp') rerender('mcp', renderMcpView);
    }
  }

  function toolPanelHtml() {
    const tools = availableTools();
    const keyword = (state.toolSearch || '').trim().toLowerCase();
    const grouped = {};
    tools.forEach(t => {
      const info = toolInfo(t.name);
      (grouped[info.group] ||= []).push(t);
    });
    let html = '';
    TOOL_GROUPS.forEach(g => {
      const items = (grouped[g.key] || []).filter(t => !keyword || t.name.toLowerCase().includes(keyword) || (t.description || '').toLowerCase().includes(keyword));
      if (!items.length) return;
      html += `<div class="tool-group-label">${esc(g.label)} <em>${items.length}</em></div>`;
      items.forEach(t => {
        const info = toolInfo(t.name);
        html += `
          <button type="button" class="tool-item ${t.name === state.selectedTool ? 'active' : ''}" data-tool="${esc(t.name)}" data-kind="${info.kind}">
            <span class="t-letter">${esc(info.glyph)}</span>
            <span class="t-main">
              <span class="t-name">${esc(t.name)} <span class="badge ${info.kind === 'read' ? 'read' : info.kind}">${esc(info.badge)}</span></span>
              <span class="t-desc">${esc(t.description || '')}</span>
            </span>
          </button>`;
      });
    });
    if (!html) html = '<div class="empty-state" style="padding:22px 12px">没有匹配的工具</div>';
    return html;
  }

  function toolResultHtml(entry) {
    if (!entry) {
      return `
        <div class="result-zone">
          <div class="table-empty">
            配置 arguments 后点击「执行工具」，结果会显示在这里。<br>
            <span class="dim">所有调用都会真实经过 <code>/mcp</code> 的 Streamable HTTP + JSON-RPC 协议。</span>
          </div>
        </div>`;
    }
    const { res, analysis } = entry;
    const ok = analysis.ok;
    let meta = `
      <div class="result-meta">
        <span class="badge ${ok ? 'ok' : 'err'}">${ok ? 'SUCCESS' : 'ERROR'}</span>
        <span class="badge neutral">HTTP ${esc(res.statusCode)}</span>
        <span class="badge neutral">${esc(entry.tool || '')}</span>
        ${entry.anonymous ? '<span class="badge warn">匿名请求</span>' : ''}
        ${res.isSse ? '<span class="badge neutral">SSE</span>' : ''}
        <span class="r-time">${esc(entry.at.toLocaleTimeString('zh-CN', { hour12: false }))} · ${Math.round(res.totalElapsedMs || res.elapsedMs || 0)} ms</span>
      </div>`;

    let tabs = `
      <div class="result-toolbar">
        <div class="tabs">
          <button type="button" class="${state.resultTab === 'result' ? 'active' : ''}" data-result-tab="result">结构化结果</button>
          <button type="button" class="${state.resultTab === 'protocol' ? 'active' : ''}" data-result-tab="protocol">原始协议</button>
        </div>
      </div>`;

    let pane = '';
    if (state.resultTab === 'protocol') {
      const handshake = res.handshake;
      const hsText = handshake
        ? `protocolVersion: ${handshake.protocolVersion}\nserver: ${handshake.initializeResult?.serverInfo?.name || '-'} ${handshake.initializeResult?.serverInfo?.version || ''}\nsession: ${handshake.sessionId || 'stateless (无会话)'}`
        : '本次请求没有握手信息';
      pane = `
        <div class="result-pane">
          <div class="lab-section-title"><span class="st">HTTP 响应元信息</span></div>
          <div class="kv-grid" style="margin-bottom:10px">
            <div class="kv-cell"><div class="k">status</div><div class="v">${esc(res.statusCode)} ${esc(res.contentType || '')}</div></div>
            <div class="kv-cell"><div class="k">auth sent</div><div class="v">${res.authSent ? 'X-Api-Key ✓' : '匿名（无凭据）'}</div></div>
            <div class="kv-cell"><div class="k">handshake</div><div class="v">${esc(handshake?.protocolVersion || '—')}</div></div>
            <div class="kv-cell"><div class="k">total / rpc</div><div class="v">${Math.round(res.totalElapsedMs || res.elapsedMs || 0)}ms / ${Math.round(res.elapsedMs || 0)}ms</div></div>
          </div>
          ${codeBlock({ content: hsText, title: 'initialize 握手', wrap: true })}
          <div style="height:10px"></div>
          ${codeBlock({ content: pretty(JSON.parse(res.requestJson || '{}')), title: '请求 JSON-RPC', language: 'json', wrap: true, highlight: true })}
          <div style="height:10px"></div>
          ${codeBlock({ content: res.rawBody || '(空响应体)', title: '响应 Body（SSE / JSON 原文）', wrap: true })}
        </div>`;
    } else if (ok) {
      const data = analysis.data;
      const dataText = typeof data === 'string' ? data : JSON.stringify(data, null, 2);
      let preview = '';
      if (data && typeof data === 'object' && !Array.isArray(data) && typeof data.items?.length === 'number') {
        preview = `<div class="success-note" style="margin-bottom:8px">返回 ${data.items.length} 行${typeof data.total === 'number' ? ` · 总计 ${data.total} 条` : ''}${typeof data.skip === 'number' ? ` · skip ${data.skip} / take ${data.take}` : ''}</div>`;
      }
      pane = `
        <div class="result-pane">
          ${preview}
          ${codeBlock({ content: dataText, title: 'structuredContent / content[0].text', language: 'json', highlight: true })}
        </div>`;
    } else {
      const structured = analysis.structured
        ? `<div style="margin-top:10px">${codeBlock({ content: JSON.stringify(analysis.structured, null, 2), title: 'structuredContent · McpToolError', language: 'json', highlight: true })}</div>`
        : '';
      pane = `
        <div class="result-pane">
          <div class="error-card">
            <div class="ec-head">
              <span>${esc(analysis.title)}</span>
              ${analysis.code !== undefined ? `<span class="ec-code">${esc(analysis.code)}</span>` : ''}
            </div>
            <div class="ec-msg">${esc(analysis.message || '')}</div>
            ${analysis.hint ? `<div class="ec-meta">提示：${esc(analysis.hint)}</div>` : ''}
            ${analysis.field ? `<div class="ec-meta">字段：${esc(analysis.field)}</div>` : ''}
          </div>
          ${structured}
          ${res.rawBody ? `<div style="margin-top:10px">${codeBlock({ content: res.rawBody, title: '原始响应 Body', wrap: true })}</div>` : ''}
        </div>`;
    }
    return `<div class="result-zone">${meta}${tabs}${pane}</div>`;
  }

  function resourceOutputHtml() {
    if (state.resourceLoading) {
      return '<div class="loading-row"><span class="spinner"></span>正在通过 MCP resources/read 读取…</div>';
    }
    if (state.resourceError) {
      return `<div class="resource-output"><div class="error-card"><div class="ec-msg">${esc(state.resourceError)}</div></div></div>`;
    }
    const out = state.resourceOutput;
    if (!out) return '';
    const { analysis, res, uri } = out;
    if (!analysis.ok) {
      return `<div class="resource-output"><div class="error-card"><div class="ec-head"><span>${esc(analysis.title)}</span>${analysis.code !== undefined ? `<span class="ec-code">${esc(analysis.code)}</span>` : ''}</div><div class="ec-msg">${esc(analysis.message || '')}</div></div></div>`;
    }
    const result = res.json?.result || {};
    const contents = result.contents || [];
    const first = contents[0] || {};
    const mime = first.mimeType || first.MimeType || 'text/plain';
    const text = first.text ?? first.Text ?? pretty(result);
    const isJson = /json/i.test(mime) || /^[\s]*[\[{]/.test(text);
    let display = text;
    let highlight = false;
    if (isJson) {
      try { display = JSON.stringify(JSON.parse(text), null, 2); highlight = true; } catch { display = text; }
    }
    return `
      <div class="resource-output">
        <div class="ro-head">
          <span><span class="badge ok">200</span> <code class="inline-code">${esc(uri)}</code> <span class="dim">· ${esc(mime)} · ${Math.round(res.totalElapsedMs || res.elapsedMs || 0)}ms</span></span>
        </div>
        ${codeBlock({ content: display, title: 'resources/read → contents[0]', wrap: !isJson, highlight })}
      </div>`;
  }

  function renderMcpView() {
    const status = state.status;
    const policy = status?.policy;
    const tools = availableTools();
    const totalTools = tools.length;
    const selected = tools.find(t => t.name === state.selectedTool);
    const info = toolInfo(state.selectedTool);
    const draft = parseDraftArgs(state.selectedTool);
    const apiKey = status?.auth?.apiKey || '';
    const endpointPath = status?.path || '/mcp';

    if (!status) {
      viewEl.innerHTML = `<div class="boot-screen"><div class="boot-spinner"></div><div>正在读取 MCP 服务状态…</div></div>`;
      return;
    }

    const policyButtons = (policy?.modes || []).map(m => `
      <button type="button" data-policy="${esc(m.mode)}" class="${policy.mode === m.mode ? 'active' : ''}" ${state.policyBusy ? 'disabled' : ''}>${esc(m.label)}</button>
    `).join('');

    const quickStrip = `
      <div class="quick-strip">
        <div class="qcard">
          <div class="q-ico"><svg viewBox="0 0 24 24"><path d="M10 14a4 4 0 005.66 0l3-3a4 4 0 00-5.66-5.66l-1.3 1.3M14 10a4 4 0 00-5.66 0l-3 3a4 4 0 005.66 5.66l1.3-1.3"/></svg></div>
          <div class="q-body">
            <div class="q-label">MCP Endpoint</div>
            <div class="q-value"><code>${esc(endpointPath)}</code> <button type="button" class="copy-btn" data-copy="${esc(status.endpoint || '')}">复制 URL</button></div>
          </div>
        </div>
        <div class="qcard">
          <div class="q-ico"><svg viewBox="0 0 24 24"><rect x="4" y="4" width="16" height="16" rx="3"/><path d="M8 9h8M8 13h8M8 17h4"/></svg></div>
          <div class="q-body">
            <div class="q-label">Server · Version</div>
            <div class="q-value"><code>${esc(status.serverName)}</code> <span class="dim">v${esc(status.serverVersion || '8.2.8')}</span></div>
          </div>
        </div>
        <div class="qcard">
          <div class="q-ico"><svg viewBox="0 0 24 24"><path d="M12 3l7 3v5c0 4.4-2.8 8.3-7 10-4.2-1.7-7-5.6-7-10V6l7-3z"/><path d="M9.5 12l1.8 1.8 3.4-3.6"/></svg></div>
          <div class="q-body">
            <div class="q-label">Authentication</div>
            <div class="q-value">${status.auth?.enabled ? `API Key · <code>${esc(status.auth.header)}</code>` : '匿名访问'}</div>
          </div>
        </div>
        <div class="qcard">
          <div class="q-ico"><svg viewBox="0 0 24 24"><path d="M4 18V9M10 18V5M16 18v-6M22 18H2"/></svg></div>
          <div class="q-body">
            <div class="q-label">Safety Limits</div>
            <div class="q-value"><span class="dim">MaxRows</span> ${esc(status.limits?.maxRows)} · <span class="dim">Select</span> ${esc(status.limits?.maxSelectItems)}</div>
          </div>
        </div>
      </div>`;

    const policyBar = `
      <div class="policy-bar card">
        <div class="pb-left">
          <div class="pb-title"><span class="badge ok">8.2.8</span> ToolFilter 运行期策略</div>
          <div class="pb-desc">${esc(policy?.description || '')} <span class="dim">未通过筛选的工具不会出现在 tools/list，直接调用网关方法也会被拒绝。</span></div>
        </div>
        <div class="policy-seg" role="group" aria-label="ToolFilter 策略">${policyButtons}</div>
      </div>`;

    const toolPanel = `
      <aside class="tool-panel card">
        <div class="tool-panel-head">
          <div class="card-head" style="margin-bottom:0">
            <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M4 7h16M4 12h16M4 17h10"/></svg></span>工具目录</div>
            <span class="badge neutral">${totalTools} tools</span>
          </div>
          <div class="tool-search">
            <svg viewBox="0 0 24 24"><circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/></svg>
            <input class="input" id="tool-search" type="search" placeholder="搜索工具名称或描述…" value="${esc(state.toolSearch || '')}" autocomplete="off">
          </div>
        </div>
        <div class="tool-list" id="tool-list">${toolPanelHtml()}</div>
      </aside>`;

    let presetsHtml = '';
    if (state.selectedTool === 'liteorm_service_invoke' && state.examples?.servicePresets?.length) {
      presetsHtml = `
        <div class="preset-row">
          <span class="preset-label">业务方法预设</span>
          ${state.examples.servicePresets.map((p, i) => `<button type="button" class="preset-chip" data-service-preset="${i}">${esc(p.label)}</button>`).join('')}
        </div>`;
    }

    const invokePanel = `
      <section class="invoke-panel card">
        <div class="invoke-head">
          <div>
            <div class="tool-title">
              <span>${esc(state.selectedTool)}</span>
              <span class="badge ${info.kind === 'read' ? 'read' : info.kind}">${esc(info.badge)}</span>
              ${info.kind === 'write' || info.kind === 'service' ? '<span class="dim" style="font-size:10.5px;font-family:var(--sans)">写入类工具，请先在 ToolFilter 中放行</span>' : ''}
            </div>
            <div class="tool-desc">${esc(selected?.description || '通过下方 JSON 参数调用 MCP 工具。')}</div>
          </div>
          <div style="display:flex;gap:6px;flex-shrink:0">
            ${copyBtn(JSON.stringify({ jsonrpc: '2.0', id: 1, method: 'tools/call', params: { name: state.selectedTool, arguments: draft.ok ? draft.value : {} } }, null, 2), '复制 JSON-RPC')}
          </div>
        </div>
        <div class="invoke-body">
          ${presetsHtml}
          <div class="editor-label">
            <span class="lbl">arguments · JSON 对象</span>
            <span style="display:flex;gap:6px">
              <button type="button" class="btn subtle tiny" id="btn-format-args">格式化</button>
              <button type="button" class="btn subtle tiny" id="btn-reset-args">重置示例</button>
            </span>
          </div>
          <div class="editor-box">
            <textarea id="args-editor" class="textarea ${draft.ok ? '' : 'invalid'}" spellcheck="false" aria-label="工具参数 JSON">${esc(state.toolArgs[state.selectedTool] ?? '{}')}</textarea>
            <div class="editor-hint" id="args-hint">${draft.ok ? `<span>JSON 有效 · ${Object.keys(draft.value || {}).length} 个顶层参数</span><span class="dim">示例参数可直接执行，也可自由修改</span>` : `<span class="err">${esc(draft.error)}</span>`}</div>
          </div>
          <div class="action-row">
            <button type="button" class="btn primary" id="btn-run-tool">
              <svg viewBox="0 0 24 24"><path d="M7 5l12 7-12 7V5z"/></svg>执行工具
            </button>
            <button type="button" class="btn ghost" id="btn-anon-tool">${status.auth?.enabled ? '模拟匿名调用' : '匿名状态'}</button>
            <span class="spacer"></span>
            <span class="dim" style="font-size:11.5px">真实调用 <code class="inline-code">POST ${esc(endpointPath)}</code></span>
          </div>
          ${toolResultHtml(state.lastRpc)}
          <div class="call-history">
            <h4><span class="status-dot" style="width:6px;height:6px"></span>会话调用记录 <span class="dim">(${state.mcpLog.length})</span></h4>
            ${state.mcpLog.length ? `<div class="history-list">${state.mcpLog.map((h, i) => `
              <button type="button" class="history-item" data-history="${i}">
                <span class="history-dot ${h.analysis?.ok ? '' : 'err'}"></span>
                <span class="h-tool">${esc(h.isResource ? `${h.tool} · ${h.args?.uri || ''}` : h.tool)}</span>
                <span class="h-meta">${h.anonymous ? '匿名 · ' : ''}${h.res.statusCode || 0} · ${Math.round(h.res.totalElapsedMs || h.res.elapsedMs || 0)}ms · ${esc(h.at.toLocaleTimeString('zh-CN', { hour12: false }))}</span>
              </button>`).join('')}</div>` : '<div class="history-empty">暂无调用记录，执行一次工具后会出现在这里。</div>'}
          </div>
        </div>
      </section>`;

    const resourceSamples = state.examples?.resourceSamples || [
      { uri: 'liteorm://expr-format', label: 'Expr 极简 JSON 格式说明（内置）' },
      { uri: 'liteorm://entities', label: '实体目录（内置）' },
      { uri: 'liteorm://entities/Order', label: 'Order 实体结构（内置）' }
    ];

    const resourceCard = `
      <section class="card card-pad">
        <div class="card-head">
          <div>
            <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M4 6c0-1.7 3.6-3 8-3s8 1.3 8 3-3.6 3-8 3-8-1.3-8-3zM4 6v6c0 1.7 3.6 3 8 3s8-1.3 8-3V6M4 12v6c0 1.7 3.6 3 8 3s8-1.3 8-3v-6"/></svg></span>MCP 资源浏览器</div>
            <div class="card-desc" style="margin-top:4px">内置 <code class="inline-code">liteorm://</code> 资源 + 8.2.8 自定义模板资源，点击通过 <code class="inline-code">resources/read</code> 真实读取。</div>
          </div>
          <span class="badge neutral">${resourceSamples.length} samples</span>
        </div>
        <div class="resource-list">
          ${resourceSamples.map(r => `
            <button type="button" class="resource-item ${r.uri.startsWith('demo://') ? 'custom' : ''} ${state.activeResource === r.uri ? 'active' : ''}" data-resource="${esc(r.uri)}">
              <span class="r-ico">${r.uri.startsWith('demo://') ? 'CUSTOM' : 'BUILTIN'}</span>
              <span class="r-main">
                <span class="r-uri">${esc(r.uri)}</span>
                <span class="r-label">${esc(r.label || '')}</span>
              </span>
            </button>`).join('')}
        </div>
        ${resourceOutputHtml()}
      </section>`;

    const apiKeyMasked = apiKey ? '••••••••••••' + apiKey.slice(-4) : '未配置';
    const authResult = state.authResult;
    const authCard = `
      <section class="card card-pad auth-card">
        <div class="card-head">
          <div>
            <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><rect x="5" y="10" width="14" height="10" rx="2"/><path d="M8 10V7a4 4 0 018 0v3M12 14v2"/></svg></span>鉴权与远程调用</div>
            <div class="card-desc" style="margin-top:4px">MCP 与远程网关共用同一套 API Key / Bearer 票据鉴权。</div>
          </div>
        </div>
        <div class="auth-row"><span class="k">鉴权状态</span><span class="v">${status.auth?.enabled ? '<span class="badge ok">已启用</span>' : '<span class="badge neutral">未启用</span>'}</span></div>
        <div class="auth-row"><span class="k">API Key 请求头</span><span class="v">${esc(status.auth?.header || 'X-Api-Key')}</span></div>
        <div class="auth-row"><span class="k">演示 API Key</span><span class="v"><span id="api-key-text" data-key="${esc(apiKey)}" data-visible="0">${esc(apiKeyMasked)}</span> <button type="button" class="btn subtle tiny" id="btn-toggle-key">显示</button></span></div>
        <div class="auth-row"><span class="k">票据有效期</span><span class="v">${esc(status.auth?.ticketLifetimeMinutes || 120)} 分钟</span></div>
        <div class="auth-row"><span class="k">远程调用端点</span><span class="v">POST /api/remote/invoke</span></div>
        <div class="auth-actions">
          <button type="button" class="btn ghost small" id="btn-anon-auth">不带凭据请求 → 验证 401</button>
          <button type="button" class="btn ghost small" id="btn-signin" ${status.auth?.enabled ? '' : 'disabled'}>API Key 换取 Bearer 票据</button>
          <button type="button" class="btn ghost small" data-copy="${esc(status.signInEndpoint || '')}">复制登录地址</button>
        </div>
        ${authResult ? `<div class="auth-result">${authResult.kind === 'signin'
          ? (authResult.ok
            ? codeBlock({ content: pretty(authResult.data), title: 'POST /api/remote/signin → 200', language: 'json', highlight: true, wrap: true })
            : `<div class="error-card"><div class="ec-head"><span>登录失败</span><span class="ec-code">HTTP ${esc(authResult.status)}</span></div><div class="ec-msg">${esc(authResult.message)}</div></div>`)
          : ''}</div>` : ''}
      </section>`;

    const featureStrip = `
      <div class="feature-strip">
        <div class="fs-item"><span class="fs-badge">8.2.8</span><div><b>ToolFilter 统一门控</b><p>取代 EnableWriteOperations，按工具名同时控制 tools/list 暴露与全部网关方法调用。</p></div></div>
        <div class="fs-item"><span class="fs-badge">NEW</span><div><b>自定义工具与模板资源</b><p><code>demo_order_pulse</code> 调用业务服务，<code>demo://orders/{orderNo}</code> 使用独立 DI 作用域。</p></div></div>
        <div class="fs-item"><span class="fs-badge">NEW</span><div><b>liteorm_service_invoke</b><p>用相同解析规则调用 [Service] 业务方法，自动校验权限并返回 outArguments。</p></div></div>
        <div class="fs-item"><span class="fs-badge">NEW</span><div><b>动态投影与结构化错误</b><p><code>liteorm_query_dynamic</code> 执行 SelectExpr 聚合；错误返回 McpToolError（errorCode / hint）。</p></div></div>
      </div>`;

    const init = state.catalog?.initialize || {};
    const instructions = init.instructions ? codeBlock({ content: init.instructions, title: `initialize · serverInfo ${init.serverInfo?.name || ''} ${init.serverInfo?.version || ''}`, wrap: true }) : '';

    const content = `
      <section class="page-head">
        <div>
          <div class="eyebrow"><span class="dot"></span>MODEL CONTEXT PROTOCOL · STREAMABLE HTTP + STDIO</div>
          <h1>让 AI 直接理解并操作你的 <span class="grad">领域模型</span></h1>
          <p>LiteOrm 8.2.8 把实体元数据、Expr 校验、数据访问与业务服务封装为标准 MCP 工具。这个工作台中的每次执行，都会真实经过 <code>${esc(endpointPath)}</code> 端点完成 JSON-RPC 握手与调用。</p>
        </div>
        <div class="hero-metrics">
          <div class="metric"><div class="metric-v" id="m-tool-count">${totalTools}</div><div class="metric-l">当前暴露工具</div></div>
          <div class="metric"><div class="metric-v">${esc(policy?.mode || '--')}</div><div class="metric-l">ToolFilter 策略</div></div>
          <div class="metric"><div class="metric-v">8.2.8</div><div class="metric-l">LiteOrm 版本</div></div>
        </div>
      </section>
      ${quickStrip}
      ${policyBar}
      <div class="mcp-grid">
        ${toolPanel}
        ${invokePanel}
      </div>
      <div class="mcp-lower">
        ${resourceCard}
        <div style="display:flex;flex-direction:column;gap:16px;min-width:0">
          ${authCard}
          <div class="card card-pad">
            <div class="card-head">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M12 3v3M12 18v3M3 12h3M18 12h3M5.6 5.6l2.1 2.1M16.3 16.3l2.1 2.1M18.4 5.6l-2.1 2.1M7.7 16.3l-2.1 2.1"/></svg></span>8.2.8 MCP 重点能力</div>
            </div>
            ${featureStrip}
          </div>
        </div>
      </div>
      ${instructions ? `<div style="margin-top:16px">${instructions}</div>` : ''}
      ${state.catalogError ? `<div class="form-error" style="margin-top:16px">MCP 目录加载失败：${esc(state.catalogError)}</div>` : ''}
    `;
    viewEl.innerHTML = `<div id="view-root">${content}</div>`;

    attachMcpEvents();
  }

  function attachMcpEvents() {
    const view = viewEl;
    const root = $('#view-root', view) || view;

    const search = $('#tool-search', view);
    if (search) {
      search.addEventListener('input', () => {
        state.toolSearch = search.value;
        const list = $('#tool-list', view);
        if (list) list.innerHTML = toolPanelHtml();
      });
    }

    root.addEventListener('click', e => {
      const toolBtn = e.target.closest('[data-tool]');
      if (toolBtn) {
        state.selectedTool = toolBtn.dataset.tool;
        state.resultTab = 'result';
        rerender('mcp', renderMcpView);
        return;
      }
      const policyBtn = e.target.closest('[data-policy]');
      if (policyBtn) { changePolicy(policyBtn.dataset.policy); return; }
      const tabBtn = e.target.closest('[data-result-tab]');
      if (tabBtn) { state.resultTab = tabBtn.dataset.resultTab; rerender('mcp', renderMcpView); return; }
      const presetBtn = e.target.closest('[data-service-preset]');
      if (presetBtn) {
        const p = state.examples.servicePresets[Number(presetBtn.dataset.servicePreset)];
        if (p) {
          state.toolArgs.liteorm_service_invoke = pretty({ service: p.service, method: p.method, arguments: p.arguments });
          rerender('mcp', renderMcpView);
          toast(`已填入预设：${p.label}`, 'ok');
        }
        return;
      }
      const resourceBtn = e.target.closest('[data-resource]');
      if (resourceBtn) { readResource(resourceBtn.dataset.resource); return; }
      const historyBtn = e.target.closest('[data-history]');
      if (historyBtn) {
        const entry = state.mcpLog[Number(historyBtn.dataset.history)];
        if (entry && !entry.isResource) {
          state.selectedTool = entry.tool;
          state.toolArgs[entry.tool] = pretty(entry.args);
          state.lastRpc = entry;
          state.resultTab = 'result';
          rerender('mcp', renderMcpView);
        }
        return;
      }
    });

    const editor = $('#args-editor', view);
    const hint = $('#args-hint', view);
    if (editor) {
      editor.addEventListener('input', () => {
        state.toolArgs[state.selectedTool] = editor.value;
        const parsed = parseDraftArgs(state.selectedTool);
        editor.classList.toggle('invalid', !parsed.ok);
        if (hint) {
          hint.innerHTML = parsed.ok
            ? `<span>JSON 有效 · ${Object.keys(parsed.value || {}).length} 个顶层参数</span><span class="dim">示例参数可直接执行，也可自由修改</span>`
            : `<span class="err">${esc(parsed.error)}</span>`;
        }
      });
    }

    const runBtn = $('#btn-run-tool', view);
    if (runBtn) runBtn.addEventListener('click', () => executeSelectedTool(false));
    const anonBtn = $('#btn-anon-tool', view);
    if (anonBtn) anonBtn.addEventListener('click', () => executeSelectedTool(true));

    const formatBtn = $('#btn-format-args', view);
    if (formatBtn) formatBtn.addEventListener('click', () => {
      const parsed = parseDraftArgs(state.selectedTool);
      if (!parsed.ok) { toast(parsed.error, 'err'); return; }
      state.toolArgs[state.selectedTool] = pretty(parsed.value);
      rerender('mcp', renderMcpView);
    });

    const resetBtn = $('#btn-reset-args', view);
    if (resetBtn) resetBtn.addEventListener('click', () => {
      const ex = state.examples?.examples?.[state.selectedTool];
      if (ex === undefined) { toast('该工具没有内置示例参数', 'err'); return; }
      state.toolArgs[state.selectedTool] = pretty(ex);
      rerender('mcp', renderMcpView);
      toast('已重置为示例参数', 'ok');
    });

    const toggleKey = $('#btn-toggle-key', view);
    if (toggleKey) toggleKey.addEventListener('click', () => {
      const el = $('#api-key-text', view);
      if (!el) return;
      const visible = el.dataset.visible === '1';
      const key = el.dataset.key || '';
      el.dataset.visible = visible ? '0' : '1';
      el.textContent = visible ? ('••••••••••••' + key.slice(-4)) : (key || '未配置');
      toggleKey.textContent = visible ? '显示' : '隐藏';
    });

    const anonAuth = $('#btn-anon-auth', view);
    if (anonAuth) anonAuth.addEventListener('click', () => {
      const draft = parseDraftArgs(state.selectedTool);
      executeSelectedTool(true, draft.ok ? draft.value : {});
    });

    const signin = $('#btn-signin', view);
    if (signin) signin.addEventListener('click', async () => {
      const key = state.status?.auth?.apiKey || '';
      signin.disabled = true;
      try {
        const res = await fetch('/api/remote/signin', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ grantType: 1, apiKey: key })
        });
        const data = await res.json().catch(() => null);
        state.authResult = { kind: 'signin', ok: res.ok, status: res.status, data, message: data?.Error || data?.error || `HTTP ${res.status}` };
        if (res.ok) toast('已签发 Bearer 票据，后续可携带 Authorization: Bearer <ticket>', 'ok');
        else toast(`登录失败：HTTP ${res.status}`, 'err');
      } catch (e) {
        state.authResult = { kind: 'signin', ok: false, status: 0, message: String(e.message || e) };
        toast(`登录失败：${e.message}`, 'err');
      } finally {
        signin.disabled = false;
        rerender('mcp', renderMcpView);
      }
    });
  }

  // ============================================================
  // 数据浏览器
  // ============================================================
  async function loadOverview() {
    state.data.overviewLoading = true;
    try {
      state.data.overview = await api('/api/demo/overview');
    } catch (e) {
      toast(`加载概览失败：${e.message}`, 'err');
    } finally {
      state.data.overviewLoading = false;
      if (state.route === 'data') rerender('data', renderDataView);
    }
  }

  async function loadOrders() {
    const o = state.data.orders;
    o.loading = true; o.error = null;
    if (state.route === 'data') rerender('data', renderDataView);
    try {
      const q = new URLSearchParams();
      if (o.keyword) q.set('keyword', o.keyword);
      if (o.status !== '') q.set('status', o.status);
      q.set('skip', String(o.skip));
      q.set('take', String(o.take));
      const res = await api('/api/demo/orders?' + q.toString());
      o.items = res.items || [];
      o.total = res.total || 0;
      o.sql = res.sql || [];
      o.loaded = true;
    } catch (e) {
      o.error = String(e.message || e);
    } finally {
      o.loading = false;
      if (state.route === 'data') rerender('data', renderDataView);
    }
  }

  async function loadUsers() {
    const u = state.data.users;
    u.loading = true; u.error = null;
    if (state.route === 'data') rerender('data', renderDataView);
    try {
      const q = new URLSearchParams();
      if (u.keyword) q.set('keyword', u.keyword);
      const res = await api('/api/demo/users?' + q.toString());
      u.items = res.items || [];
      u.total = res.total || u.items.length;
      u.sql = res.sql || [];
      u.loaded = true;
    } catch (e) {
      u.error = String(e.message || e);
    } finally {
      u.loading = false;
      if (state.route === 'data') rerender('data', renderDataView);
    }
  }

  async function loadSales() {
    const s = state.data.sales;
    s.loading = true; s.error = null;
    if (state.route === 'data') rerender('data', renderDataView);
    try {
      const q = new URLSearchParams();
      if (s.month) q.set('month', s.month);
      const res = await api('/api/demo/sales?' + q.toString());
      s.items = res.items || [];
      s.total = res.total || s.items.length;
      s.month = res.month || s.month;
      s.sql = res.sql || [];
      s.loaded = true;
    } catch (e) {
      s.error = String(e.message || e);
    } finally {
      s.loading = false;
      if (state.route === 'data') rerender('data', renderDataView);
    }
  }

  async function ensureDataLoaded(force = false) {
    if (force || !state.data.overview) {
      await loadOverview();
    }
    if (state.data.sales && !state.data.sales.month) {
      const months = state.data.overview?.months;
      state.data.sales.month = months?.[1] || '';
    }
    if (state.route !== 'data') return;
    if (state.data.tab === 'orders' && (force || !state.data.orders.loaded)) await loadOrders();
    else if (state.data.tab === 'users' && (force || !state.data.users.loaded)) await loadUsers();
    else if (state.data.tab === 'sales' && (force || !state.data.sales.loaded)) await loadSales();
  }

  function statusPill(status) {
    const name = typeof status === 'number' ? (STATUS_ORDER[status] || String(status)) : String(status || '—');
    const cls = STATUS_CLASS[name] || 'st-neutral';
    return `<span class="status-pill ${cls}">${esc(name)}</span>`;
  }

  function renderSqlDetails(sql, label = '本次查询 SQL') {
    const list = Array.isArray(sql) ? sql : [];
    return `
      <details class="sql-details">
        <summary>查看${esc(label)} <span class="badge neutral">${list.length} 条</span></summary>
        ${list.length
          ? codeBlock({ content: list.map((s, i) => `-- SQL ${i + 1}\n${s}`).join('\n\n'), language: 'sql', title: 'LiteOrm generated SQL', wrap: true })
          : '<div class="code-empty">本次请求未捕获到 SQL（LiteOrm 会话栈为空）。</div>'}
      </details>`;
  }

  function cellHtml(key, val) {
    if (val === null || val === undefined) return '<span class="dim">—</span>';
    const keyLower = String(key).toLowerCase();
    if (keyLower === 'status') {
      if (typeof val === 'number') return statusPill(val);
      if (typeof val === 'string' && STATUS_ORDER.includes(val)) return statusPill(val);
    }
    if (typeof val === 'boolean') {
      return `<span class="badge ${val ? 'ok' : 'neutral'}">${val ? 'true' : 'false'}</span>`;
    }
    if (typeof val === 'object') {
      const text = JSON.stringify(val);
      return `<code title="${esc(text)}">${esc(text.length > 44 ? text.slice(0, 44) + '…' : text)}</code>`;
    }
    if (typeof val === 'number') {
      const moneyKey = /(amount|price|total)/i.test(key);
      return `<span title="${esc(val)}">${moneyKey ? fmtMoney(val) : fmtNum(val)}</span>`;
    }
    const str = String(val);
    if (keyLower === 'infojson') {
      return `<code title="${esc(str)}">${esc(str.length > 46 ? str.slice(0, 46) + '…' : str)}</code>`;
    }
    if (/^\d{4}-\d{2}-\d{2}T/.test(str)) {
      return `<span class="mono" style="font-size:11.5px;color:#a9bdd9">${esc(fmtTime(str))}</span>`;
    }
    const clipped = str.length > 42 ? str.slice(0, 42) + '…' : str;
    return `<span ${str.length > 42 ? `title="${esc(str)}"` : ''}>${esc(clipped)}</span>`;
  }

  function buildDataTable(rows) {
    if (!Array.isArray(rows) || !rows.length) return '<div class="empty-state">无返回记录</div>';
    const first = rows[0];
    if (typeof first !== 'object' || first === null) {
      return `<div class="code-wrap"><pre class="code-block">${esc(rows.join('\n'))}</pre></div>`;
    }
    const cols = [];
    rows.slice(0, 30).forEach(r => {
      if (r && typeof r === 'object') Object.keys(r).forEach(k => { if (!cols.includes(k)) cols.push(k); });
    });
    const numericCols = new Set();
    cols.forEach(c => {
      const v = rows.find(r => r && r[c] !== null && r[c] !== undefined)?.[c];
      if (typeof v === 'number') numericCols.add(c);
    });
    return `
      <div class="table-wrap data-table-scroll">
        <table class="data">
          <thead><tr>${cols.map(c => `<th class="${numericCols.has(c) ? 'num' : ''}">${esc(c)}</th>`).join('')}</tr></thead>
          <tbody>
            ${rows.map(r => `<tr>${cols.map(c => `<td class="${numericCols.has(c) ? 'num' : ''}">${cellHtml(c, r?.[c])}</td>`).join('')}</tr>`).join('')}
          </tbody>
        </table>
      </div>`;
  }

  function renderDataView() {
    const d = state.data;
    const ov = d.overview;
    const counts = ov?.counts;

    const stats = ov ? `
      <div class="stat-grid">
        <div class="stat-card"><div class="s-label">订单总数</div><div class="s-value">${fmtNum(counts.orders)}</div><div class="s-sub">Orders · 自动 JOIN 创建人/部门视图</div></div>
        <div class="stat-card violet"><div class="s-label">用户 / 部门</div><div class="s-value">${fmtNum(counts.users)} <span style="font-size:13px;color:var(--text-3)">/ ${fmtNum(counts.departments)}</span></div><div class="s-sub">Users & Departments · JsonNode / 自关联</div></div>
        <div class="stat-card green"><div class="s-label">订单总金额</div><div class="s-value">${fmtMoney(ov.revenue)}</div><div class="s-sub">24 条种子订单覆盖全部状态</div></div>
        <div class="stat-card amber"><div class="s-label">分表销售记录</div><div class="s-value">${fmtNum(counts.salesCurrentMonth)} <span style="font-size:13px;color:var(--text-3)">/ ${fmtNum(counts.salesPreviousMonth)}</span></div><div class="s-sub">Sales_${esc(ov.months?.[1] || '')} / Sales_${esc(ov.months?.[0] || '')}</div></div>
        <div class="stat-card"><div class="s-label">订单审计记录</div><div class="s-value">${fmtNum(counts.audits)}</div><div class="s-sub">事务下单 / 推进状态时写入</div></div>
      </div>` : '<div class="card" style="padding:18px;margin-bottom:16px"><div class="loading-row" style="padding:4px"><span class="spinner"></span>加载统计概览…</div></div>';

    let panel = '';
    if (d.tab === 'orders') panel = renderOrdersPanel();
    else if (d.tab === 'users') panel = renderUsersPanel();
    else panel = renderSalesPanel();

    const content = `
      <section class="page-head">
        <div>
          <div class="eyebrow"><span class="dot"></span>ENTITY EXPLORER · LITEORM SERVICES</div>
          <h1>数据浏览器 <span class="grad">Orders · Users · Sales</span></h1>
          <p>页面接口直接调用 LiteOrm 的 <code>IDemoOrderService</code> / <code>IUserService</code> / <code>ISalesService</code>；与 MCP 数据工具共用同一套实体映射、视图 JOIN、分表路由与参数化 SQL。</p>
        </div>
      </section>
      ${stats}
      <div class="data-tabs-row">
        <div class="entity-tabs">
          <button type="button" class="${d.tab === 'orders' ? 'active' : ''}" data-entity-tab="orders">订单 <span class="count">${ov ? counts.orders : '·'}</span></button>
          <button type="button" class="${d.tab === 'users' ? 'active' : ''}" data-entity-tab="users">用户 <span class="count">${ov ? counts.users : '·'}</span></button>
          <button type="button" class="${d.tab === 'sales' ? 'active' : ''}" data-entity-tab="sales">销售分表 <span class="count">${ov ? counts.salesCurrentMonth : '·'}</span></button>
        </div>
        <button type="button" class="btn ghost small" id="btn-refresh-data">刷新当前数据</button>
      </div>
      ${panel}
    `;
    viewEl.innerHTML = `<div id="view-root">${content}</div>`;
    attachDataEvents();
  }

  function renderOrdersPanel() {
    const o = state.data.orders;
    const statusOptions = ['全部状态', ...STATUS_ORDER];
    let body = '';
    if (o.loading) {
      body = '<div class="loading-row"><span class="spinner"></span>正在通过 LiteOrm 查询订单视图…</div>';
    } else if (o.error) {
      body = `<div class="form-error">查询失败：${esc(o.error)}</div>`;
    } else if (!o.items.length) {
      body = '<div class="empty-state"><div class="es-ico">◇</div>没有符合条件的订单，试试调整关键字或状态筛选。</div>';
    } else {
      body = `
        <div class="table-wrap">
          <table class="data">
            <thead><tr>
              <th>订单号</th><th>客户</th><th>产品</th><th class="num">数量</th><th class="num">总金额</th><th>状态</th><th>创建人 / 部门</th><th>创建时间</th><th>操作</th>
            </tr></thead>
            <tbody>
              ${o.items.map(it => {
                const next = STATUS_NEXT[it.status];
                return `<tr>
                  <td class="mono">${esc(it.orderNo)}</td>
                  <td>${esc(it.customerName)}</td>
                  <td>${esc(it.productName)}</td>
                  <td class="num">${esc(it.quantity)}</td>
                  <td class="num">${fmtMoney(it.totalAmount)}</td>
                  <td>${statusPill(it.status)}</td>
                  <td>${esc(it.createdByUserName || '—')} <span class="dim">/ ${esc(it.departmentName || '—')}</span></td>
                  <td class="mono" style="font-size:11.5px;color:#a9bdd9">${esc(fmtTime(it.createdTime))}</td>
                  <td>
                    <div class="table-actions">
                      ${next ? `<button type="button" class="btn success tiny" data-advance="${esc(it.orderNo)}" data-next="${esc(next)}">推进 → ${esc(next)}</button>` : ''}
                      <button type="button" class="btn danger tiny" data-delete-order="${esc(it.id)}" data-order-no="${esc(it.orderNo)}">删除</button>
                    </div>
                  </td>
                </tr>`;
              }).join('')}
            </tbody>
          </table>
        </div>`;
    }
    const page = Math.floor(o.skip / o.take) + 1;
    const pages = Math.max(1, Math.ceil(o.total / o.take));
    return `
      <section class="card data-panel">
        <div class="data-panel-head">
          <div class="toolbar">
            <input class="input" id="order-keyword" type="search" placeholder="搜索订单号 / 客户 / 产品…" value="${esc(o.keyword)}">
            <select class="select" id="order-status" aria-label="订单状态">
              ${statusOptions.map((s, i) => `<option value="${i === 0 ? '' : i - 1}" ${String(o.status) === String(i === 0 ? '' : i - 1) ? 'selected' : ''}>${esc(s)}</option>`).join('')}
            </select>
            <button type="button" class="btn ghost small" id="btn-order-search">查询</button>
          </div>
          <div style="display:flex;gap:8px;align-items:center">
            <span class="meta">共 <b>${o.total}</b> 条 · 视图 <code class="inline-code">OrderView</code></span>
            <button type="button" class="btn primary small" id="btn-new-order">+ 新建订单</button>
          </div>
        </div>
        ${body}
        ${o.loaded && !o.error ? `<div class="pagination">
          <span class="page-info">第 ${page} / ${pages} 页 · skip ${o.skip} · take ${o.take}</span>
          <button type="button" class="btn ghost tiny" id="orders-prev" ${o.skip <= 0 ? 'disabled' : ''}>上一页</button>
          <button type="button" class="btn ghost tiny" id="orders-next" ${o.skip + o.take >= o.total ? 'disabled' : ''}>下一页</button>
        </div>` : ''}
        ${renderSqlDetails(o.sql, '订单查询 SQL（含自动 JOIN 与参数化 WHERE）')}
      </section>`;
  }

  function renderUsersPanel() {
    const u = state.data.users;
    let body = '';
    if (u.loading) body = '<div class="loading-row"><span class="spinner"></span>正在查询 UserView…</div>';
    else if (u.error) body = `<div class="form-error">查询失败：${esc(u.error)}</div>`;
    else if (!u.items.length) body = '<div class="empty-state">没有匹配的用户</div>';
    else body = buildDataTable(u.items.map(it => ({
      Id: it.id, UserName: it.userName, Age: it.age, DeptName: it.deptName, ParentDeptName: it.parentDeptName,
      Level: it.level, InfoJson: it.infoJson, CreateTime: it.createTime
    })));
    return `
      <section class="card data-panel">
        <div class="data-panel-head">
          <div class="toolbar">
            <input class="input" id="user-keyword" type="search" placeholder="搜索用户名 / 部门…" value="${esc(u.keyword)}">
            <button type="button" class="btn ghost small" id="btn-user-search">查询</button>
          </div>
          <span class="meta">共 <b>${u.total}</b> 条 · 视图 <code class="inline-code">UserView</code> · 含 JsonNode 列</span>
        </div>
        ${body}
        ${renderSqlDetails(u.sql, 'UserView 查询 SQL')}
      </section>`;
  }

  function renderSalesPanel() {
    const s = state.data.sales;
    const months = state.data.overview?.months || [];
    let body = '';
    if (s.loading) body = '<div class="loading-row"><span class="spinner"></span>正在查询销售分表…</div>';
    else if (s.error) body = `<div class="form-error">查询失败：${esc(s.error)}</div>`;
    else if (!s.items.length) body = '<div class="empty-state">该月份分表暂无数据</div>';
    else body = buildDataTable(s.items.map(it => ({
      Table: it.table, Id: it.id, ProductName: it.productName, Amount: it.amount, SaleTime: it.saleTime,
      ShipTime: it.shipTime, UserName: it.userName, DepartmentName: it.departmentName, SalesUserId: it.salesUserId
    })));
    return `
      <section class="card data-panel">
        <div class="data-panel-head">
          <div class="toolbar">
            <input class="input" id="sales-month" type="text" placeholder="yyyyMM" maxlength="6" value="${esc(s.month)}" style="width:120px">
            <button type="button" class="btn ghost small" id="btn-sales-search">查询分表</button>
            ${months.map(m => `<button type="button" class="preset-chip" data-sales-month="${esc(m)}">${esc(m)}</button>`).join('')}
          </div>
          <span class="meta">共 <b>${s.total}</b> 条 · 物理表 <code class="inline-code">Sales_${esc(s.month || '')}</code> · AutoExpand 关联</span>
        </div>
        ${body}
        ${renderSqlDetails(s.sql, '分表查询 SQL（FROM Sales_yyyyMM）')}
      </section>`;
  }

  function openOrderModal() {
    modalRoot.innerHTML = `
      <div class="modal-backdrop" data-modal-close="1">
        <div class="modal" role="dialog" aria-modal="true" aria-labelledby="order-modal-title">
          <div class="modal-head">
            <h3 id="order-modal-title">新建订单 · 事务写入</h3>
            <button type="button" class="modal-close" data-modal-close="1" aria-label="关闭">×</button>
          </div>
          <div class="modal-body">
            <form id="order-form">
              <div class="form-grid">
                <div class="field"><label for="of-customer">客户名称 *</label><input class="input" id="of-customer" name="customerName" required maxlength="80" placeholder="例如 Contoso" value="Contoso"></div>
                <div class="field"><label for="of-product">产品名称 *</label><input class="input" id="of-product" name="productName" required maxlength="80" placeholder="例如 Laptop" value="Laptop"></div>
                <div class="field"><label for="of-qty">数量 *</label><input class="input" id="of-qty" name="quantity" type="number" min="1" step="1" required value="1"></div>
                <div class="field"><label for="of-price">单价（¥）*</label><input class="input" id="of-price" name="unitPrice" type="number" min="0.01" step="0.01" required value="299"></div>
                <div class="field full"><label for="of-note">备注</label><input class="input" id="of-note" name="note" maxlength="200" placeholder="可选" value="created via demo UI"></div>
              </div>
              <div class="dim" style="font-size:11.5px;margin-top:10px">提交后调用 <code class="inline-code">IDemoBusinessService.CreateOrderAsync</code>：在同一事务中写入 Orders 与 OrderAudits。</div>
              <div id="order-form-error" class="form-error" style="display:none"></div>
              <div class="modal-foot">
                <button type="button" class="btn ghost" data-modal-close="1">取消</button>
                <button type="submit" class="btn primary" id="order-submit">创建订单</button>
              </div>
            </form>
          </div>
        </div>
      </div>`;
    const close = () => { modalRoot.innerHTML = ''; };
    modalRoot.querySelectorAll('[data-modal-close]').forEach(el => el.addEventListener('click', e => {
      if (el.classList.contains('modal-close') || e.target === el) close();
    }));
    const form = $('#order-form', modalRoot);
    form.addEventListener('submit', async e => {
      e.preventDefault();
      const errEl = $('#order-form-error', modalRoot);
      errEl.style.display = 'none';
      const fd = new FormData(form);
      const payload = {
        customerName: String(fd.get('customerName') || '').trim(),
        productName: String(fd.get('productName') || '').trim(),
        quantity: Number(fd.get('quantity')),
        unitPrice: Number(fd.get('unitPrice')),
        note: String(fd.get('note') || '').trim() || null
      };
      const btn = $('#order-submit', modalRoot);
      btn.disabled = true; btn.textContent = '创建中…';
      try {
        const res = await api('/api/demo/orders', { method: 'POST', body: payload });
        close();
        toast(`订单 ${res.order?.orderNo || ''} 创建成功（事务提交）`, 'ok');
        state.data.orders.skip = 0;
        await loadOverview();
        if (state.data.tab === 'orders') await loadOrders();
      } catch (err) {
        errEl.textContent = err.message || String(err);
        errEl.style.display = 'block';
        btn.disabled = false; btn.textContent = '创建订单';
      }
    });
  }

  function openConfirm({ title, message, confirmLabel = '确认', danger = false }) {
    return new Promise(resolve => {
      modalRoot.innerHTML = `
        <div class="modal-backdrop" data-confirm-backdrop="1">
          <div class="modal" role="dialog" aria-modal="true" style="width:min(440px,100%)">
            <div class="modal-head">
              <h3>${esc(title)}</h3>
              <button type="button" class="modal-close" data-confirm-cancel="1" aria-label="关闭">×</button>
            </div>
            <div class="modal-body">
              <div style="color:var(--text-2);font-size:13px;line-height:1.7">${message}</div>
              <div class="modal-foot">
                <button type="button" class="btn ghost" data-confirm-cancel="1">取消</button>
                <button type="button" class="btn ${danger ? 'danger' : 'primary'}" data-confirm-ok="1">${esc(confirmLabel)}</button>
              </div>
            </div>
          </div>
        </div>`;
      const done = val => { modalRoot.innerHTML = ''; resolve(val); };
      $$('[data-confirm-cancel]', modalRoot).forEach(el => el.addEventListener('click', () => done(false)));
      $('[data-confirm-backdrop]', modalRoot).addEventListener('click', e => { if (e.target === e.currentTarget) done(false); });
      $('[data-confirm-ok]', modalRoot).addEventListener('click', () => done(true));
    });
  }

  function attachDataEvents() {
    const view = viewEl;
    const root = $('#view-root', view) || view;
    root.addEventListener('click', async e => {
      const tabBtn = e.target.closest('[data-entity-tab]');
      if (tabBtn) {
        state.data.tab = tabBtn.dataset.entityTab;
        rerender('data', renderDataView);
        ensureDataLoaded();
        return;
      }
      if (e.target.closest('#btn-refresh-data')) {
        await ensureDataLoaded(true);
        toast('已刷新当前视图', 'ok');
        return;
      }
      if (e.target.closest('#btn-order-search')) {
        const o = state.data.orders;
        o.keyword = ($('#order-keyword', view)?.value || '').trim();
        o.status = $('#order-status', view)?.value ?? '';
        o.skip = 0;
        await loadOrders();
        return;
      }
      if (e.target.closest('#orders-prev')) {
        const o = state.data.orders; o.skip = Math.max(0, o.skip - o.take); await loadOrders(); return;
      }
      if (e.target.closest('#orders-next')) {
        const o = state.data.orders; o.skip = o.skip + o.take; await loadOrders(); return;
      }
      if (e.target.closest('#btn-new-order')) { openOrderModal(); return; }
      const advBtn = e.target.closest('[data-advance]');
      if (advBtn) {
        advBtn.disabled = true;
        const orderNo = advBtn.dataset.advance;
        const next = advBtn.dataset.next;
        try {
          const res = await api(`/api/demo/orders/${encodeURIComponent(orderNo)}/advance`, { method: 'POST', body: { targetStatus: next } });
          toast(`订单 ${orderNo} 已推进为 ${res.order?.status || next}（含审计记录）`, 'ok');
          await loadOverview();
          await loadOrders();
        } catch (err) {
          toast(`推进失败：${err.message}`, 'err');
          advBtn.disabled = false;
        }
        return;
      }
      const delBtn = e.target.closest('[data-delete-order]');
      if (delBtn) {
        const id = delBtn.dataset.deleteOrder;
        const orderNo = delBtn.dataset.orderNo;
        const ok = await openConfirm({
          title: '删除订单',
          message: `确定删除订单 <code class="inline-code">${esc(orderNo)}</code>（Id=${esc(id)}）吗？该操作直接调用 <code class="inline-code">DeleteIDAsync</code>，删除后可在右上角重置演示数据。`,
          confirmLabel: '删除',
          danger: true
        });
        if (!ok) return;
        try {
          await api(`/api/demo/orders/${encodeURIComponent(id)}`, { method: 'DELETE' });
          toast(`订单 ${orderNo} 已删除`, 'ok');
          await loadOverview();
          await loadOrders();
        } catch (err) { toast(`删除失败：${err.message}`, 'err'); }
        return;
      }
      if (e.target.closest('#btn-user-search')) {
        state.data.users.keyword = ($('#user-keyword', view)?.value || '').trim();
        await loadUsers();
        return;
      }
      if (e.target.closest('#btn-sales-search')) {
        state.data.sales.month = ($('#sales-month', view)?.value || '').trim();
        await loadSales();
        return;
      }
      const monthBtn = e.target.closest('[data-sales-month]');
      if (monthBtn) {
        state.data.sales.month = monthBtn.dataset.salesMonth;
        await loadSales();
      }
    });

    root.addEventListener('keydown', e => {
      if (e.key !== 'Enter') return;
      if (e.target?.id === 'order-keyword') { e.preventDefault(); $('#btn-order-search', view)?.click(); }
      if (e.target?.id === 'user-keyword') { e.preventDefault(); $('#btn-user-search', view)?.click(); }
      if (e.target?.id === 'sales-month') { e.preventDefault(); $('#btn-sales-search', view)?.click(); }
    });
  }

  // ============================================================
  // 特性实验室
  // ============================================================
  async function ensureLabsLoaded() {
    if (!state.labs.metaLoaded) {
      try {
        state.labs.list = await api('/api/demo/labs');
        state.labs.metaLoaded = true;
      } catch (e) {
        toast(`加载实验室目录失败：${e.message}`, 'err');
      }
    }
    if (state.labs.list.length && !state.labs.selected) {
      state.labs.selected = state.labs.list[0].key;
    }
    if (state.route !== 'labs') return;
    rerender('labs', renderLabsView);
    if (state.labs.selected && !state.labs.results[state.labs.selected] && state.labs.loadingKey === null) {
      await runLab(state.labs.selected);
    }
  }

  async function runLab(key) {
    if (state.labs.loadingKey) return;
    state.labs.selected = key;
    state.labs.loadingKey = key;
    if (state.route === 'labs') rerender('labs', renderLabsView);
    try {
      const res = await api(`/api/demo/labs/${encodeURIComponent(key)}/run`, { method: 'POST', body: '{}' });
      state.labs.results[key] = res;
      if (!res.ok) toast(`实验「${res.title || key}」未通过：${(res.error || res.summary || '').slice(0, 120)}`, 'err');
    } catch (e) {
      state.labs.results[key] = { ok: false, key, title: key, summary: '', error: String(e.message || e), sql: [] };
      toast(`调用实验室接口失败：${e.message}`, 'err');
    } finally {
      state.labs.loadingKey = null;
      if (state.route === 'labs') rerender('labs', renderLabsView);
    }
  }

  function renderLabData(data) {
    if (data === null || data === undefined) return '<div class="code-empty">无返回数据</div>';
    if (Array.isArray(data)) {
      if (!data.length) return '<div class="empty-state">结果集为空</div>';
      if (typeof data[0] === 'object' && data[0] !== null && !Array.isArray(data[0])) {
        return buildDataTable(data);
      }
      return codeBlock({ content: pretty(data), language: 'json', highlight: true });
    }
    if (typeof data === 'object') {
      const entries = Object.entries(data);
      const hasNested = entries.some(([, v]) => v !== null && typeof v === 'object');
      if (!hasNested) {
        return `<div class="kv-grid">${entries.map(([k, v]) => `<div class="kv-cell"><div class="k">${esc(k)}</div><div class="v">${esc(v === null ? '—' : v)}</div></div>`).join('')}</div>`;
      }
      let html = '';
      const primitiveEntries = entries.filter(([, v]) => v === null || typeof v !== 'object');
      if (primitiveEntries.length) {
        html += `<div class="kv-grid" style="margin-bottom:10px">${primitiveEntries.map(([k, v]) => `<div class="kv-cell"><div class="k">${esc(k)}</div><div class="v">${esc(v === null ? '—' : v)}</div></div>`).join('')}</div>`;
      }
      entries.filter(([, v]) => v !== null && typeof v === 'object').forEach(([k, v]) => {
        html += `<div class="sub-result"><h4>${esc(k)}</h4>${Array.isArray(v) ? buildDataTable(v) : renderLabData(v)}</div>`;
      });
      return html;
    }
    return `<div class="kv-grid"><div class="kv-cell"><div class="k">result</div><div class="v">${esc(data)}</div></div></div>`;
  }

  function labMcpTarget(key, exprJson) {
    let parsed;
    try { parsed = JSON.parse(exprJson); } catch { return null; }
    if (key === 'dynamic-projection') {
      return { tool: 'liteorm_query_dynamic', args: { entity: 'Order', selectExpr: parsed, includeTotal: true }, label: '带入 MCP 执行动态投影' };
    }
    if (key === 'update-expr') {
      return { tool: 'liteorm_update_where', args: { entity: 'Order', updateExpr: parsed }, label: '带入 MCP 执行批量更新' };
    }
    if (key === 'lambda' || key === 'exists-related') {
      return { tool: 'liteorm_validate_expr', args: { entity: 'User', expr: parsed, mode: 'query' }, label: '在 MCP 中校验此 Expr' };
    }
    return null;
  }

  function renderLabsView() {
    const labs = state.labs;
    const selectedInfo = labs.list.find(l => l.key === labs.selected);
    const result = labs.selected ? labs.results[labs.selected] : null;
    const loading = labs.loadingKey && labs.loadingKey === labs.selected;

    const navHtml = labs.list.length
      ? labs.list.map((l, i) => `
          <button type="button" class="lab-item ${labs.selected === l.key ? 'active' : ''}" data-lab="${esc(l.key)}">
            <span class="l-num">${String(i + 1).padStart(2, '0')}</span>
            <span class="l-main"><span class="l-title">${esc(l.title)}</span><span class="l-tag">${esc(l.tag)}</span></span>
          </button>`).join('')
      : '<div class="loading-row"><span class="spinner"></span>加载实验目录…</div>';

    let runnerBody = '';
    if (!selectedInfo) {
      runnerBody = '<div class="lab-empty">请选择一个特性实验</div>';
    } else if (loading) {
      runnerBody = '<div class="lab-loading"><span class="spinner"></span>正在执行 LiteOrm 查询并捕获 SQL…</div>';
    } else if (!result) {
      runnerBody = '<div class="lab-empty">点击右上角「运行实验」开始执行</div>';
    } else {
      const summary = result.ok
        ? `<div class="lab-summary"><span class="ls-ico"><svg viewBox="0 0 24 24"><path d="M20 7L10 17l-5-5"/></svg></span><span>${esc(result.summary || '执行成功')}</span></div>`
        : `<div class="lab-summary err"><span class="ls-ico"><svg viewBox="0 0 24 24"><path d="M12 8v5M12 16.5v.2M10.3 4.2L3.4 16.5a2 2 0 001.7 3h13.8a2 2 0 001.7-3L13.7 4.2a2 2 0 00-3.4 0z"/></svg></span><span><b>执行未通过：</b>${esc(result.error || result.summary || '未知错误')}</span></div>`;

      let sections = summary;

      if (result.data !== undefined && result.data !== null) {
        sections += `
          <div>
            <div class="lab-section-title"><span class="st">执行结果</span></div>
            ${renderLabData(result.data)}
          </div>`;
      }

      if (result.meta && Object.keys(result.meta).length) {
        sections += `
          <div class="kv-grid">
            ${Object.entries(result.meta).map(([k, v]) => `<div class="lab-meta-item"><span class="k">${esc(k)}</span><span class="v">${esc(v === null || v === undefined ? '—' : typeof v === 'object' ? JSON.stringify(v) : v)}</span></div>`).join('')}
          </div>`;
      }

      if (result.sql && result.sql.length) {
        sections += `
          <div>
            <div class="lab-section-title">
              <span class="st">LiteOrm 生成的 SQL · ${result.sql.length} 条</span>
            </div>
            ${codeBlock({ content: result.sql.map((s, i) => `-- SQL ${i + 1}\n${s}`).join('\n\n'), language: 'sql', title: 'Captured SQL', wrap: true })}
          </div>`;
      }

      if (result.exprJson) {
        const mcpTarget = labMcpTarget(labs.selected, result.exprJson);
        let exprText = result.exprJson;
        try { exprText = JSON.stringify(JSON.parse(result.exprJson), null, 2); } catch { /* keep */ }
        sections += `
          <div>
            <div class="lab-section-title">
              <span class="st">Expr 极简 JSON</span>
              ${mcpTarget ? `<button type="button" class="btn ghost tiny" id="btn-lab-to-mcp">${esc(mcpTarget.label)} →</button>` : ''}
            </div>
            ${codeBlock({ content: exprText, language: 'json', title: 'Expr JSON（v8.2.7+ 极简格式）', highlight: true, wrap: true })}
          </div>`;
      }

      if (result.code) {
        sections += `
          <div>
            <div class="lab-section-title"><span class="st">C# 示例代码</span></div>
            ${codeBlock({ content: result.code, language: 'csharp', title: 'C# · LiteOrm 8.2.8' })}
          </div>`;
      }

      if (['update-expr', 'transaction-commit'].includes(labs.selected)) {
        sections += `<div class="lab-actions-note">提示：该实验会修改演示数据，可随时点击右上角「重置演示数据」恢复初始状态。</div>`;
      }

      runnerBody = sections;
    }

    const runDisabled = loading ? 'disabled' : '';
    const content = `
      <section class="page-head">
        <div>
          <div class="eyebrow"><span class="dot"></span>FEATURE LAB · 12 INTERACTIVE SCENARIOS</div>
          <h1>特性实验室 <span class="grad">把 LiteOrm 能力跑给你看</span></h1>
          <p>以 <code>LiteOrm.Demo</code> 简单示例项目为原型：表达式、关联视图、分表、窗口函数、CTE、UpdateExpr、JsonNode、声明式事务等场景全部基于 <code>LiteOrm 8.2.8</code> NuGet 包实时执行，并捕获生成的 SQL 与 Expr JSON。</p>
        </div>
      </section>
      <div class="lab-layout">
        <aside class="lab-nav card">${navHtml}</aside>
        <section class="lab-runner card">
          <div class="lab-runner-head">
            <div class="lt-wrap">
              <div class="lt-badge">
                ${selectedInfo ? `<span class="badge read">${esc(selectedInfo.tag)}</span>` : ''}
                <span class="dim" style="font-size:11.5px">KEY · ${esc(selectedInfo?.key || '')}</span>
              </div>
              <h2>${esc(selectedInfo?.title || '特性实验室')}</h2>
              <div class="lt-desc">${esc(selectedInfo?.description || '')}</div>
            </div>
            <button type="button" class="btn primary" id="btn-run-lab" ${runDisabled}>
              <svg viewBox="0 0 24 24"><path d="M7 5l12 7-12 7V5z"/></svg>${loading ? '执行中…' : (result ? '再次运行' : '运行实验')}
            </button>
          </div>
          <div class="lab-runner-body">${runnerBody}</div>
        </section>
      </div>
    `;
    viewEl.innerHTML = `<div id="view-root">${content}</div>`;
    attachLabEvents();
  }

  function attachLabEvents() {
    const view = viewEl;
    const root = $('#view-root', view) || view;
    root.addEventListener('click', e => {
      const labBtn = e.target.closest('[data-lab]');
      if (labBtn) { runLab(labBtn.dataset.lab); return; }
      if (e.target.closest('#btn-run-lab')) {
        if (state.labs.selected) runLab(state.labs.selected);
        return;
      }
      if (e.target.closest('#btn-lab-to-mcp')) {
        const result = state.labs.results[state.labs.selected];
        if (!result?.exprJson) return;
        const target = labMcpTarget(state.labs.selected, result.exprJson);
        if (target) navigateToMcpWithTool(target.tool, target.args);
      }
    });
  }

  // ============================================================
  // 接入指南
  // ============================================================
  function renderGuideView() {
    const status = state.status;
    const origin = location.origin;
    const endpoint = status?.endpoint || `${origin}/mcp`;
    const apiKey = status?.auth?.apiKey || 'liteorm-demo-key';
    const header = status?.auth?.header || 'X-Api-Key';
    const currentMonth = state.examples?.context?.currentMonth || '';

    const httpConfig = JSON.stringify({
      mcpServers: {
        'liteorm-demo': {
          type: 'streamable-http',
          url: endpoint,
          headers: { [header]: '${LITEORM_API_KEY}' }
        }
      }
    }, null, 2);

    const cliConfig = JSON.stringify({
      mcpServers: {
        'liteorm-demo': {
          command: 'liteorm-cli',
          args: ['mcp', 'serve', '--remote', origin, '--allow-write'],
          env: { LITEORM_API_KEY: '<你的 API Key>' }
        }
      }
    }, null, 2);

    const curlExample = `# 1) 标准 MCP 握手（完整客户端会随后发送 notifications/initialized）
curl -X POST ${endpoint} \\
  -H "Content-Type: application/json" \\
  -H "Accept: application/json, text/event-stream" \\
  -H "${header}: ${apiKey}" \\
  -d '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"curl-demo","version":"1.0"}}}'

# 2) 调用工具：服务端为无状态 Streamable HTTP，tools/call 可直接请求
curl -X POST ${endpoint} \\
  -H "Content-Type: application/json" \\
  -H "Accept: application/json, text/event-stream" \\
  -H "${header}: ${apiKey}" \\
  -d '{"jsonrpc":"2.0","id":2,"method":"tools/call","params":{"name":"liteorm_query","arguments":{"entity":"Order","orderBy":"TotalAmount:desc","take":3}}}'

# 响应为 SSE（event: message / data: {...}），JSON-RPC result 中包含 structuredContent
# 不带 ${header} 或 Bearer 票据访问 /mcp 会得到 HTTP 401`;

    const serverCode = `builder.Host.RegisterLiteOrm(options =>
    options.RegisterUserContext<DemoUserContext>()); // 演示用用户上下文

builder.Services.AddLiteOrmMcpGateway(options =>
{
    options.ServerName = "liteorm-demo";
    options.Assemblies = [typeof(Program).Assembly];

    // 8.2.8：使用 ToolFilter 取代 EnableWriteOperations
    // 默认 null = 只读；这里接入运行期策略，页面可实时切换
    options.ToolFilter = name => toolPolicy.IsAllowed(name);

    options.MaxRows = 200;
    options.MaxSelectItems = 64;
    options.MaxOutputCharacters = 500_000;

    // 8.2.8 扩展点：自定义工具 + 模板资源
    options.AddDemoCustomizations();
});

app.MapLiteOrmMcp("/mcp");                // Streamable HTTP，无状态模式
app.MapRemoteInvokeEndpoint();            // liteorm-cli mcp serve 远程调用入口`;

    const configJson = `{
  "Mcp": {
    "Enabled": true,
    "Path": "/mcp",
    "ServerName": "liteorm-demo",
    "Policy": "Full",                  // ReadOnly | ReadWrite | Full
    "MaxRows": 200,
    "MaxSelectItems": 64,
    "MaxOutputCharacters": 500000,
    "Auth": {
      "Enabled": true,
      "ApiKey": "liteorm-demo-key",   // 用 Mcp__Auth__ApiKey 覆盖
      "ApiKeyHeader": "X-Api-Key",
      "TicketLifetimeMinutes": 120
    }
  }
}`;

    const servicesTable = [
      ['Order', 'OrderView', '订单主表；复合索引 (Status, CreatedTime) + OrderNo 唯一索引；创建人/部门自动 JOIN'],
      ['User', 'UserView', 'JsonNode Info 列；部门与上级部门关联；复合索引 (DeptId, Age)'],
      ['SalesRecord', 'SalesRecordView', 'IArged 按 yyyyMM 分表 Sales_yyyyMM；AutoExpand 展开销售员与部门'],
      ['Department', 'DepartmentView', '自关联上级部门 + 负责人关联'],
      ['OrderAudit', '—', '订单创建 / 状态流转审计，与订单写入处于同一事务']
    ];

    viewEl.innerHTML = `
      <section class="page-head">
        <div>
          <div class="eyebrow"><span class="dot"></span>CONNECT · MCP CLIENTS & SERVER</div>
          <h1>接入指南 <span class="grad">把 LiteOrm.Demo 接到 AI 客户端</span></h1>
          <p>支持 Streamable HTTP 直连与 <code>liteorm-cli mcp serve</code> stdio 代理两种方式。演示实例开启了 API Key 鉴权，服务端默认 ToolFilter 策略可在工作台实时切换。</p>
        </div>
      </section>
      <div class="guide-grid">
        <div class="guide-col">
          <section class="card guide-card">
            <div class="card-head" style="margin-bottom:8px">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M4 6h16v12H4zM8 10l2 2-2 2M12 14h4"/></svg></span>方式一 · Streamable HTTP 直连</div>
              <span class="badge read">推荐</span>
            </div>
            <p>把下面的配置加入支持 MCP 的客户端（Trae / Cursor / Claude 等），将 API Key 放入环境变量 <code class="inline-code">LITEORM_API_KEY</code>。</p>
            ${codeBlock({ content: httpConfig, language: 'json', title: 'mcpServers · streamable-http', highlight: true })}
            <div class="key-reveal">
              <span class="dim" style="font-size:12px">本地演示默认 Key：</span>
              <code>${esc(apiKey)}</code>
              ${copyBtn(apiKey, '复制 Key')}
              <span class="dim" style="font-size:11.5px">请求头 <code class="inline-code">${esc(header)}</code></span>
            </div>
            <p class="note">端点为无状态 Streamable HTTP；单次请求可独立完成 <code>initialize → tools/call</code>，无需维护 Mcp-Session-Id。</p>
          </section>

          <section class="card guide-card">
            <div class="card-head" style="margin-bottom:8px">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M5 7l5 5-5 5M12 17h7"/></svg></span>方式二 · liteorm-cli stdio 代理</div>
              <span class="badge service">STDIO</span>
            </div>
            <p>只支持 stdio 的客户端可使用 <code class="inline-code">liteorm-cli mcp serve</code>：CLI 作为本地 stdio 服务端，通过远程调用协议访问本项目的 <code>/api/remote/invoke</code>。</p>
            ${codeBlock({ content: cliConfig, language: 'json', title: 'mcpServers · liteorm-cli', highlight: true })}
            <p class="note">写入工具与 <code class="inline-code">liteorm_service_invoke</code> 需要双重门控：CLI 侧追加 <code>--allow-write</code>，服务端也要由 <code class="inline-code">ToolFilter</code> 放行。不传 <code>--allow-write</code> 时只暴露只读工具。</p>
          </section>

          <section class="card guide-card">
            <div class="card-head" style="margin-bottom:8px">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M5 5h14v14H5zM8 9l3 3-3 3M13 15h4"/></svg></span>协议调试（curl）</div>
            </div>
            <p>MCP 端点接受 JSON-RPC 2.0 请求，使用 Streamable HTTP 传输；下例演示握手与工具调用。本项目页面上的工作台也通过本机回环地址真实请求同一个 <code class="inline-code">/mcp</code> 端点。</p>
            ${codeBlock({ content: curlExample, language: 'bash', title: 'curl · /mcp' })}
            <p class="note">不带 <code class="inline-code">${esc(header)}</code> 或 Bearer 票据访问 <code class="inline-code">/mcp</code> 会得到 HTTP 401 <code class="inline-code">{"Error":"Authentication required."}</code>；凭证有效但无权访问返回 403。</p>
          </section>

          <section class="card guide-card">
            <div class="card-head" style="margin-bottom:8px">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M12 3l2.7 5.5 6.1.9-4.4 4.3 1 6.1-5.4-2.9-5.4 2.9 1-6.1L3.2 9.4l6.1-.9L12 3z"/></svg></span>AI 使用 LiteOrm MCP 的推荐流程</div>
            </div>
            <div class="steps">
              <div class="step"><span class="s-n">1</span><div class="s-body"><div class="s-title">发现实体与服务</div><div class="s-desc"><code>liteorm_list_entities</code> / <code>liteorm_describe_entity</code> / <code>liteorm_describe_entity_relations</code>，或直接读取 <code>liteorm://entities</code> 资源。</div></div></div>
              <div class="step"><span class="s-n">2</span><div class="s-body"><div class="s-title">读取 Expr 格式并提供给模型</div><div class="s-desc"><code>liteorm://expr-format</code> 返回极简 JSON 语法、操作符与 <code>$select</code> / <code>$update</code> 示例。</div></div></div>
              <div class="step"><span class="s-n">3</span><div class="s-body"><div class="s-title">构造并校验表达式</div><div class="s-desc">用 <code>liteorm_validate_expr</code> 检查结构；列名按 <code>columns[].propertyName</code> 对齐。</div></div></div>
              <div class="step"><span class="s-n">4</span><div class="s-body"><div class="s-title">查询、计数、动态投影</div><div class="s-desc"><code>liteorm_query</code> 支持 filter / orderBy / 分页；<code>liteorm_query_dynamic</code> 执行 <code>SelectExpr</code> 分组聚合；结果受 <code>MaxRows</code>、<code>MaxSelectItems</code>、<code>MaxOutputCharacters</code> 限制。</div></div></div>
              <div class="step"><span class="s-n">5</span><div class="s-body"><div class="s-title">写入或调用业务服务</div><div class="s-desc"><code>liteorm_insert / update / delete / update_where</code> 与 <code>liteorm_service_invoke</code> 仅在 ToolFilter 放行时可用；删除必须提供主键或条件。</div></div></div>
              <div class="step"><span class="s-n">6</span><div class="s-body"><div class="s-title">按结构化错误修正参数</div><div class="s-desc">工具错误以 <code>isError=true</code> 返回 <code>McpToolError { errorCode, message, hint?, field? }</code>，例如 <code>tool_disabled</code> / <code>invalid_argument</code> / <code>output_too_large</code>。</div></div></div>
            </div>
          </section>
        </div>

        <div class="guide-col">
          <section class="card guide-card">
            <div class="card-head" style="margin-bottom:10px">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M4 6h16M4 12h16M4 18h16"/></svg></span>8.2.8 MCP 特性矩阵</div>
              <span class="badge ok">v8.2.8</span>
            </div>
            <div class="feature-matrix">
              <div class="fm-item"><div class="fm-t"><span class="badge read">BREAKING</span>ToolFilter 门控</div><div class="fm-d">移除 <code>EnableWriteOperations</code>，默认只读；<code>ToolFilter</code> 同时约束 <code>tools/list</code> 暴露与全部网关方法。</div></div>
              <div class="fm-item"><div class="fm-t"><span class="badge read">NEW</span>动态投影查询</div><div class="fm-d"><code>liteorm_query_dynamic</code> 接收完整 <code>SelectExpr</code>；未指定 <code>resultType</code> 时返回字典行，标量仅支持基础类型白名单。</div></div>
              <div class="fm-item"><div class="fm-t"><span class="badge service">NEW</span>服务方法调用</div><div class="fm-d"><code>liteorm_service_invoke</code> 按名称/参数绑定调用 <code>[Service]</code> 方法，fail-closed 校验 <code>[ServicePermission]</code>。</div></div>
              <div class="fm-item"><div class="fm-t"><span class="badge read">NEW</span>关联关系元数据</div><div class="fm-d"><code>liteorm_describe_entity_relations</code> 与 <code>liteorm://relations/{entity}</code> 暴露正反向关联；实体元数据新增 <code>indexes[]</code>。</div></div>
              <div class="fm-item"><div class="fm-t"><span class="badge custom">NEW</span>自定义工具与资源</div><div class="fm-d">通过 <code>LiteOrmMcpOptions.AddTool / AddResource</code> 扩展，处理器获得独立 DI 作用域；本项目提供 <code>demo_order_pulse</code> 与 <code>demo://orders/{orderNo}</code>。</div></div>
              <div class="fm-item"><div class="fm-t"><span class="badge read">NEW</span>Expr 格式资源</div><div class="fm-d">内置 <code>liteorm://expr-format</code>（text/plain），直接告诉 AI 极简 JSON 写法，无需把语法硬编码进提示词。</div></div>
              <div class="fm-item"><div class="fm-t"><span class="badge warn">NEW</span>输出限制与错误</div><div class="fm-d"><code>MaxRows</code> / <code>MaxSelectItems</code> / <code>MaxOutputCharacters</code> 防止结果过大；错误统一为 <code>McpToolError</code>，不再截断输出。</div></div>
              <div class="fm-item"><div class="fm-t"><span class="badge neutral">AUTH</span>统一鉴权</div><div class="fm-d">API Key（请求头或 <code>/api/remote/signin</code> 换票据）与 Bearer 票据同时保护 <code>/mcp</code> 与 <code>/api/remote/invoke</code>。</div></div>
            </div>
          </section>

          <section class="card guide-card">
            <div class="card-head" style="margin-bottom:8px">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M5 4h14v16H5zM8 8h8M8 12h8M8 16h5"/></svg></span>Demo 实体与服务速览</div>
            </div>
            <div class="table-wrap">
              <table class="data" style="min-width:0">
                <thead><tr><th>实体 / 视图</th><th>演示要点</th></tr></thead>
                <tbody>
                  ${servicesTable.map(([e, v, note]) => `<tr><td class="mono" style="white-space:nowrap">${esc(e)}${v && v !== '—' ? `<br><span class="dim">→ ${esc(v)}</span>` : ''}</td><td>${esc(note)}</td></tr>`).join('')}
                </tbody>
              </table>
            </div>
            <p class="note"><code class="inline-code">IDemoBusinessService</code> 暴露 6 个方法：<code>GetOrderPulseAsync</code>、<code>GetOrderByNoAsync</code>、<code>CreateOrderAsync</code>、<code>AdvanceOrderAsync</code>、<code>GetProductSalesAsync</code>、<code>RegisterUserWithInitialSaleAsync</code>。</p>
          </section>

          <section class="card guide-card">
            <div class="card-head" style="margin-bottom:8px">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M8 6l-5 6 5 6M16 6l5 6-5 6"/></svg></span>服务端装配代码（8.2.8）</div>
              ${copyBtn(serverCode, '复制 C#')}
            </div>
            ${codeBlock({ content: serverCode, language: 'csharp', title: 'Program.cs' })}
          </section>

          <section class="card guide-card">
            <div class="card-head" style="margin-bottom:8px">
              <div class="card-title"><span class="ico"><svg viewBox="0 0 24 24"><path d="M12 3v3M12 18v3M3 12h3M18 12h3M5.6 5.6l2.1 2.1M16.3 16.3l2.1 2.1M18.4 5.6l-2.1 2.1M7.7 16.3l-2.1 2.1"/></svg></span>演示配置 appsettings.json</div>
            </div>
            ${codeBlock({ content: configJson, language: 'json', title: 'Mcp 配置节', highlight: true })}
            <div class="guide-tip" style="margin-top:11px"><b>生产建议：</b>保持 <code>ToolFilter = null</code>（默认只读）；确需写入时按工具名精确放行，限制数据库账号权限，并使用环境变量 <code>Mcp__Auth__ApiKey</code> 覆盖演示 Key。本项目为了本地体验默认使用 <code>Full</code> 策略，并为公开演示接口提供内置 <code>DemoUserContext</code> 以满足 8.2.8 fail-closed 权限校验。</div>
          </section>
        </div>
      </div>
    `;
  }

  // ============================================================
  // 全局事件 & 启动
  // ============================================================
  document.addEventListener('click', e => {
    const copyEl = e.target.closest('.copy-btn');
    if (copyEl) {
      copyToClipboard(copyEl.dataset.copy || '', copyEl);
    }
  });

  document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && modalRoot.innerHTML) modalRoot.innerHTML = '';
  });

  async function resetDemoData() {
    const ok = await openConfirm({
      title: '重置演示数据',
      message: '将清空并重新写入种子数据（11 个部门、22 个用户、24 条订单、近两月 48 条分表销售记录），同时恢复演示数据的初始状态。MCP 工具策略与 API Key 不受影响。',
      confirmLabel: '重置并重新写入',
      danger: true
    });
    if (!ok) return;
    try {
      const btn = document.getElementById('btn-reset-top');
      if (btn) { btn.disabled = true; btn.textContent = '重置中…'; }
      await api('/api/demo/reset', { method: 'POST', body: '{}' });
      state.data.overview = null;
      state.data.orders = { keyword: '', status: '', skip: 0, take: 10, total: 0, items: [], sql: [], loading: false, loaded: false, error: null };
      state.data.users = { keyword: '', total: 0, items: [], sql: [], loading: false, loaded: false, error: null };
      state.data.sales = { month: '', total: 0, items: [], sql: [], loading: false, loaded: false, error: null };
      state.labs.results = {};
      state.resourceOutput = null;
      state.activeResource = null;
      state.lastRpc = null;
      state.mcpLog = [];
      state.authResult = null;
      try {
        state.examples = await api('/api/mcp/examples');
        resetDraftsFromExamples();
      } catch { /* ignore */ }
      toast('演示数据已重置并重新写入种子数据', 'ok');
      renderRoute();
      if (state.route === 'data') ensureDataLoaded(true);
      if (state.route === 'labs') ensureLabsLoaded();
      if (state.route === 'mcp' && !state.resourceOutput) readResource('liteorm://expr-format', true);
    } catch (e) {
      toast(`重置失败：${e.message}`, 'err');
    } finally {
      const btn = document.getElementById('btn-reset-top');
      if (btn) { btn.disabled = false; btn.textContent = '重置演示数据'; }
    }
  }

  async function boot() {
    location.hash = location.hash || '#/mcp';
    state.route = parseRoute();
    syncNav();
    try {
      const [status, examples, catalog] = await Promise.all([
        api('/api/mcp/status'),
        api('/api/mcp/examples'),
        api('/api/mcp/catalog')
      ]);
      state.status = status;
      state.examples = examples;
      if (catalog?.error) { state.catalogError = catalog.error; state.catalog = null; }
      else state.catalog = catalog;
      resetDraftsFromExamples();
      ensureSelectedTool();
      updateChrome();
      window.addEventListener('hashchange', onRoute);
      document.getElementById('btn-reset-top')?.addEventListener('click', resetDemoData);
      // 默认读取一次内置 Expr 格式资源，让资源浏览器初始就有内容
      readResource('liteorm://expr-format', true);
      renderRoute();
    } catch (e) {
      viewEl.innerHTML = `
        <div class="card card-pad" style="max-width:640px;margin:60px auto">
          <h2 style="font-size:18px;margin-bottom:8px">无法连接演示服务</h2>
          <p class="muted" style="margin-bottom:12px">启动后端后刷新页面：<code class="inline-code">dotnet run --project LiteOrm.Demo/LiteOrm.Demo.csproj</code></p>
          <div class="form-error">${esc(e.message || e)}</div>
        </div>`;
    }
  }

  boot();
})();
