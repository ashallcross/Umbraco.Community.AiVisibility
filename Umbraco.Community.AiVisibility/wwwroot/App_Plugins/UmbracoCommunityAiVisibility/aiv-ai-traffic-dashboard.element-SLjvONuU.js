import { LitElement as M, nothing as c, html as o, css as q, property as j, state as b, customElement as G } from "@umbraco-cms/backoffice/external/lit";
import { UmbElementMixin as K } from "@umbraco-cms/backoffice/element-api";
import { UMB_AUTH_CONTEXT as Q } from "@umbraco-cms/backoffice/auth";
import { A as V, a as Y } from "./authenticated-fetch-Dotc30dn.js";
var W = Object.defineProperty, Z = Object.getOwnPropertyDescriptor, S = (t) => {
  throw TypeError(t);
}, p = (t, e, i, a) => {
  for (var r = a > 1 ? void 0 : a ? Z(e, i) : e, n = t.length - 1, f; n >= 0; n--)
    (f = t[n]) && (r = (a ? f(e, i, r) : f(r)) || r);
  return a && r && W(e, i, r), r;
}, X = (t, e, i) => e.has(t) || S("Cannot " + i), J = (t, e, i) => e.has(t) ? S("Cannot add the same private member more than once") : e instanceof WeakSet ? e.add(t) : e.set(t, i), l = (t, e, i) => (X(t, e, "access private method"), i), s, A, h, m, _, k, d, g, U, R, y, v, E, P, z, I, B, F;
const tt = "/umbraco/management/api/v1/aivisibility/analytics/requests", et = "/umbraco/management/api/v1/aivisibility/analytics/classifications", at = "/umbraco/management/api/v1/aivisibility/analytics/summary", it = "/umbraco/management/api/v1/aivisibility/analytics/top-pages", st = "/umbraco/management/api/v1/aivisibility/analytics/bots", lt = "/umbraco/management/api/v1/aivisibility/analytics/retention", rt = 50, ot = 7, nt = 200;
function H(t) {
  switch (t) {
    case "AiTraining":
    case "AiSearchRetrieval":
    case "AiUserTriggered":
      return "primary";
    case "AiDeprecated":
      return "warning";
    case "HumanBrowser":
      return "positive";
    default:
      return "default";
  }
}
function ut() {
  const t = /* @__PURE__ */ new Date(), e = Date.UTC(t.getUTCFullYear(), t.getUTCMonth(), t.getUTCDate());
  return new Date(e).toISOString();
}
function T(t) {
  return (/* @__PURE__ */ new Date(`${t}T00:00:00.000Z`)).toISOString();
}
let u = class extends K(M) {
  constructor() {
    super(...arguments), J(this, s), this._state = { kind: "loading" }, this._filter = l(this, s, A).call(this), this._retentionDays = null, this._lastClassifications = [], this._dateRangeError = null, this._inflight = null;
  }
  connectedCallback() {
    super.connectedCallback(), l(this, s, k).call(this), l(this, s, d).call(this);
  }
  disconnectedCallback() {
    this._inflight?.abort(), this._inflight = null, super.disconnectedCallback();
  }
  render() {
    return o`
      <uui-box headline="AI Traffic">
        ${this._state.kind === "loading" ? o`<uui-loader-bar></uui-loader-bar>` : c}
        ${l(this, s, z).call(this)}
        ${l(this, s, I).call(this)}
        ${this._state.kind === "error" ? o`
              <div role="alert" class="error-banner">
                <span>${this._state.message}</span>
                <uui-button
                  look="primary"
                  @click=${() => {
      l(this, s, d).call(this);
    }}
                >
                  Retry
                </uui-button>
              </div>
            ` : c}
        ${this._state.kind === "auth-error" ? o`
              <div role="alert" class="error-banner">
                <span
                  >Could not authenticate with the Backoffice — please refresh and try
                  again</span
                >
                <uui-button look="primary" @click=${() => window.location.reload()}>
                  Refresh
                </uui-button>
              </div>
            ` : c}
        ${l(this, s, B).call(this)}
        ${l(this, s, F).call(this)}
      </uui-box>
    `;
  }
};
s = /* @__PURE__ */ new WeakSet();
A = function() {
  const t = /* @__PURE__ */ new Date(), e = Date.UTC(t.getUTCFullYear(), t.getUTCMonth(), t.getUTCDate()), i = new Date(e + 864e5);
  return {
    fromDate: new Date(e - ot * 864e5).toISOString().slice(0, 10),
    toDate: i.toISOString().slice(0, 10),
    selectedClasses: /* @__PURE__ */ new Set(),
    selectedBot: null,
    page: 1,
    pageSize: rt
  };
};
h = async function(t, e) {
  return Y(() => this.getContext(Q), t, { signal: e });
};
m = function(t) {
  const e = T(this._filter.fromDate), i = T(this._filter.toDate), a = new URLSearchParams();
  if (a.append("from", e), a.append("to", i), t) {
    for (const r of this._filter.selectedClasses) a.append("class", r);
    a.append("page", String(this._filter.page)), a.append("pageSize", String(this._filter.pageSize));
  }
  return `?${a.toString()}`;
};
_ = function(t) {
  const e = new URLSearchParams(l(this, s, m).call(this, !1));
  for (const i of this._filter.selectedClasses) e.append("class", i);
  return t && this._filter.selectedBot && e.append("bot", this._filter.selectedBot), `?${e.toString()}`;
};
k = async function() {
  try {
    const t = new AbortController(), e = await l(this, s, h).call(this, lt, t.signal);
    if (!e.ok) return;
    const i = await e.json();
    this._retentionDays = i.durationDays;
  } catch {
  }
};
d = async function() {
  if (this._dateRangeError !== null) return;
  this._inflight?.abort();
  const t = new AbortController();
  this._inflight = t, this._state = { kind: "loading" };
  const e = l(this, s, m).call(this, !0), i = l(this, s, m).call(this, !1);
  try {
    const [a, r, n, f, $] = await Promise.all([
      l(this, s, h).call(this, `${tt}${e}`, t.signal),
      l(this, s, h).call(this, `${et}${i}`, t.signal),
      l(this, s, h).call(this, `${at}${i}`, t.signal),
      l(this, s, h).call(this, `${it}${l(this, s, _).call(this, !0)}`, t.signal),
      l(this, s, h).call(this, `${st}${l(this, s, _).call(this, !1)}`, t.signal)
    ]);
    if (t.signal.aborted) return;
    if (!a.ok) {
      this._state = {
        kind: "error",
        message: await l(this, s, g).call(this, a)
      };
      return;
    }
    if (!r.ok) {
      this._state = {
        kind: "error",
        message: await l(this, s, g).call(this, r)
      };
      return;
    }
    if (!n.ok) {
      this._state = {
        kind: "error",
        message: await l(this, s, g).call(this, n)
      };
      return;
    }
    for (const C of [f, $])
      if (!C.ok) {
        this._state = { kind: "error", message: await l(this, s, g).call(this, C) };
        return;
      }
    const w = await a.json(), x = await r.json(), L = await n.json();
    this._lastClassifications = x;
    const O = await f.json(), N = await $.json();
    this._state = { kind: "ready", requests: w, classifications: x, summary: L, topPages: O, bots: N };
    const D = w.rangeFrom.slice(0, 10);
    D !== this._filter.fromDate && (this._filter = { ...this._filter, fromDate: D });
  } catch (a) {
    if (a?.name === "AbortError") return;
    if (a instanceof V) {
      this._state = { kind: "auth-error" };
      return;
    }
    const r = a?.message ?? "Failed to load AI Traffic data";
    this._state = { kind: "error", message: r };
  }
};
g = async function(t) {
  try {
    const e = await t.json();
    return e.detail ?? e.title ?? `HTTP ${t.status}`;
  } catch {
    return `HTTP ${t.status}`;
  }
};
U = function(t) {
  const e = t.target.value;
  this._filter = { ...this._filter, fromDate: e, selectedBot: null, page: 1 }, l(this, s, y).call(this);
};
R = function(t) {
  const e = t.target.value;
  this._filter = { ...this._filter, toDate: e, selectedBot: null, page: 1 }, l(this, s, y).call(this);
};
y = function() {
  if (this._filter.fromDate && this._filter.toDate && this._filter.fromDate > this._filter.toDate) {
    this._dateRangeError = "From date cannot be after To date";
    return;
  }
  this._dateRangeError = null, l(this, s, d).call(this);
};
v = function(t) {
  const e = new Set(this._filter.selectedClasses);
  e.has(t) ? e.delete(t) : e.add(t), this._filter = { ...this._filter, selectedClasses: e, selectedBot: null, page: 1 }, l(this, s, d).call(this);
};
E = function(t) {
  const e = this._filter.selectedBot === t ? null : t;
  this._filter = { ...this._filter, selectedBot: e }, l(this, s, d).call(this);
};
P = function(t) {
  const i = t.target.current ?? 1;
  i !== this._filter.page && (this._filter = { ...this._filter, page: i }, l(this, s, d).call(this));
};
z = function() {
  const t = this._state.kind === "ready" ? this._state.summary : null, e = t ? t.totalRequests.toLocaleString() : "…", i = t?.firstSeenUtc ? new Date(t.firstSeenUtc).toLocaleString() : "—", a = t?.lastSeenUtc ? new Date(t.lastSeenUtc).toLocaleString() : "—", r = ut().slice(0, 10);
  return o`
      <div class="header-row">
        <label
          >From
          <input
            type="date"
            .value=${this._filter.fromDate}
            min="2020-01-01"
            max=${r}
            @change=${l(this, s, U)}
          />
        </label>
        <label
          >To
          <input
            type="date"
            .value=${this._filter.toDate}
            min="2020-01-01"
            max=${r}
            @change=${l(this, s, R)}
          />
        </label>
        <span class="summary-line">
          Showing ${e} requests from ${i} to ${a}
        </span>
      </div>
      ${this._dateRangeError !== null ? o`<uui-form-validation-message>${this._dateRangeError}</uui-form-validation-message>` : c}
    `;
};
I = function() {
  const t = this._state.kind === "ready" ? this._state.classifications : this._lastClassifications;
  return t.length === 0 ? this._state.kind === "ready" ? o`<div class="chips muted">No classifications recorded for this range.</div>` : c : o`
      <div class="chips" role="group" aria-label="Filter by user-agent classification">
        ${t.map((e) => {
    const i = this._filter.selectedClasses.has(e.class), a = i ? "primary" : "outline", r = H(e.class);
    return o`
            <uui-tag
              class="chip"
              tabindex="0"
              role="button"
              aria-pressed=${i ? "true" : "false"}
              look=${a}
              color=${r}
              @click=${() => l(this, s, v).call(this, e.class)}
              @keydown=${(n) => {
      (n.key === "Enter" || n.key === " ") && (n.preventDefault(), l(this, s, v).call(this, e.class));
    }}
            >
              ${e.class} (${e.count.toLocaleString()})
            </uui-tag>
          `;
  })}
      </div>
    `;
};
B = function() {
  if (this._state.kind !== "ready" || this._state.requests.total === 0) return c;
  const { topPages: t, bots: e } = this._state, i = this._filter.selectedBot;
  return o`
      <div class="reports">
        <section aria-labelledby="aiv-top-pages">
          <h3 id="aiv-top-pages">Top pages${i ? ` requested by ${i}` : ""}</h3>
          ${t.length === 0 ? o`<p class="muted">No pages for this filter.</p>` : o`
                <uui-table aria-label="Top pages">
                  <uui-table-head>
                    <uui-table-head-cell>Path</uui-table-head-cell>
                    <uui-table-head-cell>Culture</uui-table-head-cell>
                    <uui-table-head-cell>Hits</uui-table-head-cell>
                    <uui-table-head-cell>Last request</uui-table-head-cell>
                  </uui-table-head>
                  ${t.map(
    (a) => o`
                      <uui-table-row>
                        <uui-table-cell class="path">${a.path}</uui-table-cell>
                        <uui-table-cell>${a.culture || "—"}</uui-table-cell>
                        <uui-table-cell>${a.hits.toLocaleString()}</uui-table-cell>
                        <uui-table-cell>${new Date(a.lastSeenUtc).toLocaleString()}</uui-table-cell>
                      </uui-table-row>
                    `
  )}
                </uui-table>
              `}
        </section>
        <section aria-labelledby="aiv-bots">
          <h3 id="aiv-bots">Bots</h3>
          ${e.length === 0 ? o`<p class="muted">No known bots for this filter.</p>` : o`
                <uui-table aria-label="Hits by bot">
                  <uui-table-head>
                    <uui-table-head-cell>Bot</uui-table-head-cell>
                    <uui-table-head-cell>UA Class</uui-table-head-cell>
                    <uui-table-head-cell>Hits</uui-table-head-cell>
                  </uui-table-head>
                  ${e.map(
    (a) => o`
                      <uui-table-row>
                        <uui-table-cell>
                          <uui-button
                            compact
                            look=${i === a.botName ? "primary" : "outline"}
                            label=${`Show top pages for ${a.botName}`}
                            aria-pressed=${i === a.botName ? "true" : "false"}
                            @click=${() => l(this, s, E).call(this, a.botName)}
                            >${a.botName}</uui-button
                          >
                        </uui-table-cell>
                        <uui-table-cell>${a.class}</uui-table-cell>
                        <uui-table-cell>${a.hits.toLocaleString()}</uui-table-cell>
                      </uui-table-row>
                    `
  )}
                </uui-table>
              `}
        </section>
      </div>
      <h3>Requests</h3>
    `;
};
F = function() {
  if (this._state.kind !== "ready") return c;
  const t = this._state.requests;
  if (t.total === 0) {
    const e = new Date(t.rangeFrom), i = this._retentionDays !== null && this._retentionDays > 0 && e < new Date(Date.now() - this._retentionDays * 864e5);
    return o`
        <div role="status" class="empty-state">
          <p>
            No AI traffic recorded yet for this filter. The package is logging — check back
            later.
          </p>
          ${i ? o`<p class="retention-hint">
                Retention is configured to ${this._retentionDays} days; older data is not
                available.
              </p>` : c}
        </div>
      `;
  }
  return o`
      <uui-table>
        <uui-table-head>
          <uui-table-head-cell>Timestamp</uui-table-head-cell>
          <uui-table-head-cell>Path</uui-table-head-cell>
          <uui-table-head-cell>Content Key</uui-table-head-cell>
          <uui-table-head-cell>Culture</uui-table-head-cell>
          <uui-table-head-cell>UA Class</uui-table-head-cell>
          <uui-table-head-cell>Bot</uui-table-head-cell>
          <uui-table-head-cell>Referrer</uui-table-head-cell>
        </uui-table-head>
        ${t.items.map((e) => {
    const i = e.path.length > 80 ? `${e.path.slice(0, 77)}…` : e.path, a = e.contentKey ? `${e.contentKey.slice(0, 8)}…` : "—", r = e.referrerHost ?? "—";
    return o`
            <uui-table-row title=${e.createdUtc}>
              <uui-table-cell>${new Date(e.createdUtc).toLocaleString()}</uui-table-cell>
              <uui-table-cell title=${e.path}>${i}</uui-table-cell>
              <uui-table-cell title=${e.contentKey ?? ""}>${a}</uui-table-cell>
              <uui-table-cell>${e.culture || "—"}</uui-table-cell>
              <uui-table-cell>
                <uui-tag look="primary" color=${H(e.userAgentClass)}>
                  ${e.userAgentClass}
                </uui-tag>
              </uui-table-cell>
              <uui-table-cell>${e.botName ?? "—"}</uui-table-cell>
              <uui-table-cell>${r}</uui-table-cell>
            </uui-table-row>
          `;
  })}
      </uui-table>
      ${t.totalCappedAt ? o`
            <div class="cap-footer">
              Showing first ${t.totalCappedAt.toLocaleString()} results — narrow your
              date range or add a classification filter to see more.
            </div>
          ` : c}
      ${t.totalPages > 1 ? o`
            <uui-pagination
              total=${Math.min(t.totalPages, nt)}
              current=${t.page}
              @change=${l(this, s, P)}
            ></uui-pagination>
          ` : c}
    `;
};
u.styles = [
  q`
      :host {
        display: block;
        padding: var(--uui-size-layout-1, 24px);
      }
      .header-row {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-4, 16px);
        align-items: end;
        margin-bottom: var(--uui-size-space-4, 16px);
      }
      .header-row label {
        display: flex;
        flex-direction: column;
        font-size: var(--uui-size-3, 14px);
        color: var(--uui-color-text-alt, #6c7077);
      }
      .header-row input[type="date"] {
        margin-top: 4px;
        padding: 6px 8px;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        border-radius: 3px;
      }
      .summary-line {
        font-size: var(--uui-size-3, 14px);
        color: var(--uui-color-text-alt, #6c7077);
        margin-left: auto;
      }
      .chips {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2, 8px);
        margin-bottom: var(--uui-size-space-4, 16px);
      }
      .chips.muted {
        color: var(--uui-color-text-alt, #6c7077);
        font-style: italic;
      }
      .chip {
        cursor: pointer;
      }
      .reports {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(min(100%, 420px), 1fr));
        gap: var(--uui-size-space-5, 18px);
        margin-bottom: var(--uui-size-space-5, 18px);
      }
      .path {
        overflow-wrap: anywhere;
      }
      p.muted {
        color: var(--uui-color-text-alt, #6c7077);
      }
      .empty-state {
        padding: var(--uui-size-space-6, 24px);
        text-align: center;
        color: var(--uui-color-text-alt, #6c7077);
      }
      .retention-hint {
        font-size: var(--uui-size-3, 14px);
        color: var(--uui-color-text-alt, #6c7077);
        margin-top: var(--uui-size-space-2, 8px);
      }
      .error-banner {
        display: flex;
        gap: var(--uui-size-space-3, 12px);
        align-items: center;
        padding: var(--uui-size-space-3, 12px);
        border: 1px solid var(--uui-color-danger, #d42054);
        background: var(--uui-color-danger-emphasis, rgba(212, 32, 84, 0.08));
        border-radius: 3px;
        margin-bottom: var(--uui-size-space-4, 16px);
      }
      .cap-footer {
        font-size: var(--uui-size-3, 14px);
        color: var(--uui-color-text-alt, #6c7077);
        margin-top: var(--uui-size-space-2, 8px);
        font-style: italic;
      }
      uui-table {
        margin-top: var(--uui-size-space-2, 8px);
      }
      uui-pagination {
        display: block;
        margin-top: var(--uui-size-space-4, 16px);
      }
    `
];
p([
  j({ attribute: !1 })
], u.prototype, "manifest", 2);
p([
  b()
], u.prototype, "_state", 2);
p([
  b()
], u.prototype, "_filter", 2);
p([
  b()
], u.prototype, "_retentionDays", 2);
p([
  b()
], u.prototype, "_lastClassifications", 2);
p([
  b()
], u.prototype, "_dateRangeError", 2);
u = p([
  G("aiv-ai-traffic-dashboard")
], u);
const ft = u, gt = u;
export {
  u as AiVisibilityAiTrafficDashboardElement,
  gt as default,
  ft as element
};
