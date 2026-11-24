/**
 * Estado centralizado del Frontend.
 * En producción, la autenticación y las operaciones CRUD se conectan a los endpoints REST del Backend.
 */
const API_URL = 'http://localhost:5219/api';

const state = {
  currentUser: null,
  token: null,
  report: [],
  series: [],
  currentView: 'dashboard',
  currentStep: 1,
  users: [
    { id: 1, name: 'Carlos Mendoza', email: 'admin@facturpro.mx', pass: 'Admin123*', role: 'Administrador', active: true },
    { id: 2, name: 'Laura Sánchez', email: 'facturista@facturpro.mx', pass: 'Fact123*', role: 'Facturista', active: true },
    { id: 3, name: 'Roberto Díaz', email: 'consulta@facturpro.mx', pass: 'Cons123*', role: 'Consulta', active: true }
  ],
  clients: [
    { id: 1, rfc: 'GRU980412AB1', name: 'Grupo Industrial del Centro S.A. de C.V.', regimen: '601', cp: '06600', email: 'cxp@grupoindustrial.mx' },
    { id: 2, rfc: 'LOG020915XY9', name: 'Logística y Distribución Metropolitana S.A.', regimen: '601', cp: '54000', email: 'facturas@logistica-metro.com' }
  ],
  products: [
    { id: 1, sat: '81111500', unit: 'E48', desc: 'Licenciamiento y soporte de software empresarial', price: 25000, iva: 16 },
    { id: 2, sat: '78101800', unit: 'E48', desc: 'Servicio de distribución y logística regional', price: 14500, iva: 16 }
  ],
  concepts: [
    { productId: 1, desc: 'Licenciamiento y soporte de software empresarial', qty: '', price: '', discount: '', ivaRate: 16, retRate: 1.25 }
  ],
  invoices: [
    {
      id: 'INV-1040',
      uuid: '8F4E2A10-9C3B-4D1E-A771-112233445566',
      clientName: 'Grupo Industrial del Centro S.A. de C.V.',
      rfc: 'GRU980412AB1',
      date: '2026-11-18',
      total: 56800.00,
      balance: 16800.00,
      status: 'TIMBRADA'
    },
    {
      id: 'INV-1041',
      uuid: '3A1B9C7D-4E2F-48A1-9B0C-77889900AABB',
      clientName: 'Logística y Distribución Metropolitana S.A.',
      rfc: 'LOG020915XY9',
      date: '2026-11-21',
      total: 16820.00,
      balance: 0.00,
      status: 'PAGADA'
    }
  ],
  audit: [
    { ts: '2026-11-23 10:15', actor: 'Carlos Mendoza (Administrador)', action: 'TIMBRADO_CFDI', detail: 'Comprobante INV-1041 certificado en PAC sandbox.' },
    { ts: '2026-11-23 11:02', actor: 'Laura Sánchez (Facturista)', action: 'PAGO_REGISTRADO', detail: 'Abono de $40,000.00 aplicado a INV-1040.' }
  ]
};

const VIEW_PERMISSIONS = {
  dashboard: ['Administrador', 'Facturista', 'Consulta'],
  facturacion: ['Administrador', 'Facturista'],
  comprobantes: ['Administrador', 'Facturista', 'Consulta'],
  catalogos: ['Administrador', 'Facturista'],
  administracion: ['Administrador']
};

const currency = (n) => new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' }).format(Number(n || 0));
const escapeHtml = (str) => String(str).replace(/[&<>"']/g, (m) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[m]));

function showToast(message, type = 'info') {
  const colors = {
    info: 'bg-slate-900 text-white border-slate-700',
    success: 'bg-emerald-700 text-white border-emerald-500',
    warn: 'bg-amber-600 text-white border-amber-400'
  };
  const el = document.createElement('div');
  el.className = `px-4 py-3 rounded-lg border shadow-lg text-sm ${colors[type] || colors.info}`;
  el.textContent = message;
  document.getElementById('toastContainer').appendChild(el);
  setTimeout(() => el.remove(), 3500);
}

function logAudit(action, detail) {
  const now = new Date().toISOString().slice(0, 16).replace('T', ' ');
  const actor = state.currentUser ? `${state.currentUser.name} (${state.currentUser.role})` : 'Sistema';
  state.audit.unshift({ ts: now, actor, action, detail });
  renderAudit();
}

function hasRole(allowedRoles) {
  if (!state.currentUser) return false;
  return allowedRoles.includes(state.currentUser.role);
}

function canOperateInvoices() {
  return hasRole(['Administrador', 'Facturista']);
}

// Llamada a la API con token. Regresa los datos o null si hubo error (ya mostrado en un toast).
async function api(path, options = {}) {
  let res;
  try {
    res = await fetch(`${API_URL}${path}`, {
      ...options,
      headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${state.token}` }
    });
  } catch (_) {
    showToast('No se pudo conectar con el servidor.', 'warn');
    return null;
  }
  if (res.status === 401) {
    showToast('Tu sesión expiró. Inicia sesión de nuevo.', 'warn');
    logout();
    return null;
  }
  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    showToast(data.mensaje || 'Ocurrió un error en el servidor.', 'warn');
    return null;
  }
  return data;
}

/* ==================== AUTENTICACIÓN Y GUARDIA DE ROLES ==================== */

async function login(email, password) {
  let res;
  try {
    res = await fetch(`${API_URL}/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password })
    });
  } catch (_) {
    return { ok: false, message: 'No se pudo conectar con el servidor. Intenta más tarde.' };
  }

  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    return { ok: false, message: data.mensaje || 'Error al iniciar sesión.' };
  }

  const user = data.usuario;
  state.token = data.token;
  state.currentUser = { id: user.id, name: user.nombre, email: user.email, role: user.rol };
  sessionStorage.setItem('facturpro_session', JSON.stringify({ token: state.token, user: state.currentUser }));
  logAudit('INICIO_SESION', `Acceso autorizado al sistema con rol ${user.rol}.`);
  enterApp();
  return { ok: true };
}

function logout() {
  if (state.currentUser) {
    logAudit('CIERRE_SESION', `El usuario ${state.currentUser.email} cerró sesión.`);
  }
  state.currentUser = null;
  state.token = null;
  sessionStorage.removeItem('facturpro_session');
  document.getElementById('appShell').classList.add('hidden');
  document.getElementById('loginScreen').classList.remove('hidden');
  document.getElementById('loginForm').reset();
}

function enterApp() {
  document.getElementById('loginScreen').classList.add('hidden');
  document.getElementById('appShell').classList.remove('hidden');

  document.getElementById('sessionUserName').textContent = state.currentUser.name;
  document.getElementById('sessionUserEmail').textContent = state.currentUser.email;
  document.getElementById('sessionRoleBadge').textContent = state.currentUser.role;

  // Mostrar u ocultar botones según el rol autenticado
  document.querySelectorAll('[data-roles]').forEach((el) => {
    const allowed = el.dataset.roles.split(',').map((r) => r.trim());
    el.classList.toggle('hidden', !hasRole(allowed));
  });

  if (canOperateInvoices()) loadCatalogs();
  renderConcepts();
  renderDashboard();
  renderInvoices();
  renderCatalogs();
  renderUsers();
  renderAudit();
  switchView('dashboard');
}

function switchView(viewName) {
  const allowed = VIEW_PERMISSIONS[viewName] || [];
  if (!hasRole(allowed)) {
    showToast('Tu perfil no tiene permisos para acceder a este módulo.', 'warn');
    return;
  }

  state.currentView = viewName;
  Object.keys(VIEW_PERMISSIONS).forEach((v) => {
    document.getElementById(`view-${v}`).classList.toggle('hidden', v !== viewName);
  });

  document.querySelectorAll('.nav-btn').forEach((btn) => {
    const active = btn.dataset.view === viewName;
    const isHidden = btn.classList.contains('hidden');
    btn.className = `${isHidden ? 'hidden ' : ''}nav-btn w-full flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium ${
      active ? 'bg-blue-700 text-white' : 'text-slate-300 hover:bg-slate-800 hover:text-white'
    }`;
  });

  const meta = {
    dashboard: ['Tablero y Reportes', 'Ventas, cobranza, facturas pendientes y exportación'],
    facturacion: ['Emitir Factura en 3 Pasos', 'Flujo ágil conforme a requerimientos de usabilidad y CFDI 4.0'],
    comprobantes: ['Facturas, Pagos y Notas', 'Consulta de XML/PDF, complementos de pago y cancelaciones'],
    catalogos: ['Clientes y Productos', 'Administración de datos fiscales y claves SAT'],
    administracion: ['Usuarios y Bitácora', 'Administración de cuentas, roles y auditoría del sistema']
  };
  document.getElementById('viewTitle').textContent = meta[viewName][0];
  document.getElementById('viewSubtitle').textContent = meta[viewName][1];
}

/* ==================== RENDERIZADO DE MÓDULOS ==================== */

async function renderDashboard() {
  const filter = document.getElementById('filterStatus').value;
  const query = filter === 'ALL' ? '' : `?estado=${filter}`;

  const data = await api(`/tablero${query}`);
  if (!data) return;

  const rows = data.facturas.map((f) => ({
    id: f.folio,
    uuid: f.uuid || '',
    clientName: f.cliente,
    rfc: f.rfc,
    date: f.fecha.slice(0, 10),
    total: f.total,
    balance: f.saldo,
    status: f.estado
  }));
  state.report = rows;

  const badgeMap = {
    TIMBRADA: 'bg-blue-100 text-blue-800',
    PAGADA: 'bg-emerald-100 text-emerald-800',
    CANCELADA: 'bg-rose-100 text-rose-800'
  };

  document.getElementById('reportTableBody').innerHTML = rows.map((inv) => `
    <tr>
      <td class="py-2.5 px-3 font-mono font-medium">${escapeHtml(inv.id)}</td>
      <td class="py-2.5 px-3">${escapeHtml(inv.clientName)} <span class="text-xs text-slate-400">(${escapeHtml(inv.rfc)})</span></td>
      <td class="py-2.5 px-3">${escapeHtml(inv.date)}</td>
      <td class="py-2.5 px-3 text-right font-medium">${currency(inv.total)}</td>
      <td class="py-2.5 px-3 text-right ${inv.balance > 0 ? 'text-amber-700 font-semibold' : 'text-slate-500'}">${currency(inv.balance)}</td>
      <td class="py-2.5 px-3"><span class="px-2 py-0.5 rounded-full text-xs font-medium ${badgeMap[inv.status] || 'bg-slate-100'}">${escapeHtml(inv.status)}</span></td>
    </tr>
  `).join('');

  const kpi = data.indicadores;
  document.getElementById('kpiVentas').textContent = currency(kpi.ventas);
  document.getElementById('kpiCobranza').textContent = currency(kpi.cobranza);
  document.getElementById('kpiPendiente').textContent = currency(kpi.pendiente);
  document.getElementById('kpiTimbrados').textContent = String(kpi.timbrados);
}

// Series, clientes y productos desde la API
async function loadCatalogs() {
  const [series, clientes, productos] = await Promise.all([api('/series'), api('/clientes'), api('/productos')]);
  if (!series || !clientes || !productos) return;

  state.series = series;
  state.clients = clientes.map((c) => ({
    id: c.id, rfc: c.rfc, name: c.razonSocial, regimen: c.regimenFiscal, cp: c.codigoPostal, email: c.email
  }));
  state.products = productos.map((p) => ({
    id: p.id, sat: p.claveSat, unit: p.claveUnidad, desc: p.descripcion, price: p.precioUnitario, iva: p.tasaIva
  }));

  populateSeriesSelect();
  populateClientSelect();
  renderCatalogs();
}

function populateSeriesSelect() {
  document.getElementById('invSerie').innerHTML = state.series.map((s) =>
    `<option value="${s.id}">Serie ${escapeHtml(s.serie)} — Folio #${s.siguienteFolio} (${escapeHtml(s.descripcion || '')})</option>`
  ).join('');
}

function populateClientSelect() {
  const sel = document.getElementById('invClient');
  sel.innerHTML = state.clients.map((c) => `<option value="${c.id}">${escapeHtml(c.name)} (${escapeHtml(c.rfc)})</option>`).join('');
  if (state.clients[0]) document.getElementById('invEmail').value = state.clients[0].email;
}

function setStep(step) {
  state.currentStep = step;
  [1, 2, 3].forEach((s) => {
    document.getElementById(`step-${s}`).classList.toggle('hidden', s !== step);
    const ind = document.getElementById(`stepIndicator-${s}`);
    ind.className = s === step
      ? 'p-3 rounded-lg bg-blue-50 border border-blue-200 font-semibold text-blue-700'
      : 'p-3 rounded-lg bg-slate-50 border border-slate-200 text-slate-500';
  });
  if (step === 3) renderSummary();
}

function calculateTotals() {
  let subtotal = 0;
  let descuentos = 0;
  let iva = 0;
  let retenciones = 0;

  state.concepts.forEach((item) => {
    const bruto = Number(item.qty || 0) * Number(item.price || 0);
    const desc = Math.min(Number(item.discount || 0), bruto);
    const base = Math.max(0, bruto - desc);
    subtotal += bruto;
    descuentos += desc;
    iva += base * (Number(item.ivaRate || 0) / 100);
    retenciones += base * (Number(item.retRate || 0) / 100);
  });

  const total = Math.max(0, subtotal - descuentos + iva - retenciones);
  document.getElementById('calcSubtotal').textContent = currency(subtotal);
  document.getElementById('calcDescuento').textContent = `-${currency(descuentos)}`;
  document.getElementById('calcIva').textContent = currency(iva);
  document.getElementById('calcRet').textContent = `-${currency(retenciones)}`;
  document.getElementById('calcTotal').textContent = currency(total);
  return { subtotal, descuentos, iva, retenciones, total };
}

function conceptImporte(c) {
  const bruto = Number(c.qty || 0) * Number(c.price || 0);
  const base = Math.max(0, bruto - Number(c.discount || 0));
  return base + base * (Number(c.ivaRate || 0) / 100) - base * (Number(c.retRate || 0) / 100);
}

function renderConcepts() {
  const tbody = document.getElementById('conceptsBody');
  tbody.innerHTML = state.concepts.map((c, idx) => {
    const importe = conceptImporte(c);

    return `
      <tr>
        <td class="p-2"><input data-idx="${idx}" data-field="desc" value="${escapeHtml(c.desc)}" class="concept-input w-full border border-slate-300 rounded px-2 py-1 text-xs" /></td>
        <td class="p-2"><input data-idx="${idx}" data-field="qty" type="number" min="1" step="1" value="${c.qty}" class="concept-input w-full border border-slate-300 rounded px-2 py-1 text-xs text-right" /></td>
        <td class="p-2"><input data-idx="${idx}" data-field="price" type="number" min="0" step="0.01" value="${c.price}" class="concept-input w-full border border-slate-300 rounded px-2 py-1 text-xs text-right" /></td>
        <td class="p-2"><input data-idx="${idx}" data-field="discount" type="number" min="0" step="0.01" value="${c.discount}" class="concept-input w-full border border-slate-300 rounded px-2 py-1 text-xs text-right" /></td>
        <td class="p-2"><input data-idx="${idx}" data-field="ivaRate" type="number" min="0" step="0.01" value="${c.ivaRate}" class="concept-input w-full border border-slate-300 rounded px-2 py-1 text-xs text-right" /></td>
        <td class="p-2"><input data-idx="${idx}" data-field="retRate" type="number" min="0" step="0.01" value="${c.retRate}" class="concept-input w-full border border-slate-300 rounded px-2 py-1 text-xs text-right" /></td>
        <td id="conceptImporte-${idx}" class="p-2 text-right font-medium text-xs">${currency(importe)}</td>
        <td class="p-2 text-center">
          ${state.concepts.length > 1 ? `<button type="button" data-remove="${idx}" class="btn-remove-concept text-rose-600 hover:underline text-xs">Quitar</button>` : ''}
        </td>
      </tr>
    `;
  }).join('');

  document.querySelectorAll('.concept-input').forEach((inp) => {
    inp.addEventListener('input', (e) => {
      const idx = Number(e.target.dataset.idx);
      const field = e.target.dataset.field;
      state.concepts[idx][field] = field === 'desc' ? e.target.value : Number(e.target.value);
      document.getElementById(`conceptImporte-${idx}`).textContent = currency(conceptImporte(state.concepts[idx]));
      calculateTotals();
    });
  });

  document.querySelectorAll('.btn-remove-concept').forEach((btn) => {
    btn.addEventListener('click', (e) => {
      state.concepts.splice(Number(e.target.dataset.remove), 1);
      renderConcepts();
    });
  });

  calculateTotals();
}

function renderSummary() {
  const client = state.clients.find((c) => String(c.id) === String(document.getElementById('invClient').value)) || state.clients[0];
  const totals = calculateTotals();
  document.getElementById('invoiceSummaryCard').innerHTML = `
    <p><strong>Serie/Folio:</strong> ${escapeHtml(document.getElementById('invSerie').selectedOptions[0]?.text || '')}</p>
    <p><strong>Receptor:</strong> ${escapeHtml(client.name)} (${escapeHtml(client.rfc)}) • Régimen ${escapeHtml(client.regimen)} • C.P. ${escapeHtml(client.cp)}</p>
    <p><strong>Método / Forma:</strong> ${escapeHtml(document.getElementById('invMetodoPago').value)} / ${escapeHtml(document.getElementById('invFormaPago').value)} • Uso ${escapeHtml(document.getElementById('invUsoCfdi').value)}</p>
    <p><strong>Conceptos registrados:</strong> ${state.concepts.length} partida(s)</p>
    <p class="text-base font-bold text-blue-700 pt-1">Total a timbrar: ${currency(totals.total)}</p>
  `;
}

function renderInvoices() {
  const writeAllowed = canOperateInvoices();
  document.getElementById('invoicesTableBody').innerHTML = state.invoices.map((inv) => `
    <tr>
      <td class="py-2.5 px-3">
        <div class="font-mono font-semibold">${escapeHtml(inv.id)}</div>
        <div class="text-[11px] text-slate-400 font-mono">${escapeHtml(inv.uuid)}</div>
      </td>
      <td class="py-2.5 px-3">${escapeHtml(inv.clientName)}</td>
      <td class="py-2.5 px-3 text-right font-medium">${currency(inv.total)}</td>
      <td class="py-2.5 px-3 text-right">${currency(inv.balance)}</td>
      <td class="py-2.5 px-3 text-xs font-semibold">${escapeHtml(inv.status)}</td>
      <td class="py-2.5 px-3 text-right space-x-2">
        <button data-download="${escapeHtml(inv.id)}" class="btn-xml text-xs text-blue-700 hover:underline">XML/PDF</button>
        ${writeAllowed && inv.status !== 'CANCELADA' && inv.balance > 0 ? `<button data-pay="${escapeHtml(inv.id)}" class="btn-pay text-xs text-emerald-700 hover:underline">Abonar</button>` : ''}
        ${writeAllowed && inv.status !== 'CANCELADA' ? `<button data-cancel="${escapeHtml(inv.id)}" class="btn-cancel text-xs text-rose-600 hover:underline">Cancelar</button>` : ''}
      </td>
    </tr>
  `).join('');

  document.querySelectorAll('.btn-xml').forEach((b) => {
    b.addEventListener('click', () => showToast(`Descargando XML y PDF de ${b.dataset.download}...`, 'info'));
  });

  document.querySelectorAll('.btn-pay').forEach((b) => {
    b.addEventListener('click', () => {
      const inv = state.invoices.find((x) => x.id === b.dataset.pay);
      if (!inv) return;
      document.getElementById('payInvoiceId').value = inv.id;
      document.getElementById('payInvoiceLabel').textContent = `${inv.id} — Saldo pendiente: ${currency(inv.balance)}`;
      document.getElementById('payAmount').max = inv.balance;
      document.getElementById('payAmount').value = inv.balance;
      const modal = document.getElementById('paymentModal');
      modal.classList.remove('hidden');
      modal.classList.add('flex');
    });
  });

  document.querySelectorAll('.btn-cancel').forEach((b) => {
    b.addEventListener('click', () => {
      const inv = state.invoices.find((x) => x.id === b.dataset.cancel);
      if (!inv) return;
      inv.status = 'CANCELADA';
      inv.balance = 0;
      logAudit('CANCELACION_CFDI', `Se canceló el comprobante ${inv.id} ante el PAC.`);
      showToast(`Comprobante ${inv.id} cancelado.`, 'warn');
      renderInvoices();
      renderDashboard();
    });
  });
}

function renderCatalogs() {
  document.getElementById('clientsList').innerHTML = state.clients.map((c) => `
    <div class="py-2.5 flex items-center justify-between gap-2">
      <div>
        <p class="font-medium text-slate-900">${escapeHtml(c.name)}</p>
        <p class="text-xs text-slate-500">RFC: ${escapeHtml(c.rfc)} • Régimen ${escapeHtml(c.regimen)} • CP ${escapeHtml(c.cp)}</p>
      </div>
      <span class="text-xs text-slate-500">${escapeHtml(c.email)}</span>
    </div>
  `).join('');

  document.getElementById('productsList').innerHTML = state.products.map((p) => `
    <div class="py-2.5 flex items-center justify-between gap-2">
      <div>
        <p class="font-medium text-slate-900">${escapeHtml(p.desc)}</p>
        <p class="text-xs text-slate-500">SAT: ${escapeHtml(p.sat)} • Unidad: ${escapeHtml(p.unit)} • IVA ${p.iva}%</p>
      </div>
      <span class="font-semibold text-slate-800">${currency(p.price)}</span>
    </div>
  `).join('');
}

function renderUsers() {
  if (!hasRole(['Administrador'])) return;
  document.getElementById('usersTableBody').innerHTML = state.users.map((u) => `
    <tr>
      <td class="py-2.5 px-3 font-medium">${escapeHtml(u.name)}</td>
      <td class="py-2.5 px-3 text-xs">${escapeHtml(u.email)}</td>
      <td class="py-2.5 px-3 text-xs font-semibold">${escapeHtml(u.role)}</td>
      <td class="py-2.5 px-3">
        <span class="px-2 py-0.5 rounded-full text-xs ${u.active ? 'bg-emerald-100 text-emerald-800' : 'bg-slate-200 text-slate-600'}">
          ${u.active ? 'Activo' : 'Suspendido'}
        </span>
      </td>
      <td class="py-2.5 px-3 text-right space-x-2">
        ${u.id !== state.currentUser.id ? `
          <button data-toggle-user="${u.id}" class="btn-toggle-user text-xs text-blue-700 hover:underline">
            ${u.active ? 'Suspender' : 'Activar'}
          </button>
        ` : '<span class="text-xs text-slate-400">Sesión actual</span>'}
      </td>
    </tr>
  `).join('');

  document.querySelectorAll('.btn-toggle-user').forEach((btn) => {
    btn.addEventListener('click', () => {
      const target = state.users.find((u) => u.id === Number(btn.dataset.toggleUser));
      if (!target) return;
      target.active = !target.active;
      logAudit('ESTADO_USUARIO', `Usuario ${target.email} marcado como ${target.active ? 'Activo' : 'Suspendido'}.`);
      renderUsers();
      showToast(`Estado actualizado para ${target.name}.`, 'info');
    });
  });
}

function renderAudit() {
  document.getElementById('auditTableBody').innerHTML = state.audit.map((a) => `
    <tr>
      <td class="py-2 px-3 font-mono text-xs text-slate-500">${escapeHtml(a.ts)}</td>
      <td class="py-2 px-3 text-xs font-medium">${escapeHtml(a.actor)}</td>
      <td class="py-2 px-3"><span class="bg-slate-100 text-slate-800 px-2 py-0.5 rounded text-xs font-mono">${escapeHtml(a.action)}</span></td>
      <td class="py-2 px-3 text-xs text-slate-700">${escapeHtml(a.detail)}</td>
    </tr>
  `).join('');
}

/* ==================== EVENTOS ==================== */

document.getElementById('loginForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const errEl = document.getElementById('loginError');
  errEl.classList.add('hidden');
  const res = await login(document.getElementById('loginEmail').value, document.getElementById('loginPassword').value);
  if (!res.ok) {
    errEl.textContent = res.message;
    errEl.classList.remove('hidden');
  }
});

document.querySelectorAll('.demo-fill').forEach((btn) => {
  btn.addEventListener('click', () => {
    document.getElementById('loginEmail').value = btn.dataset.demoEmail;
    document.getElementById('loginPassword').value = btn.dataset.demoPass;
  });
});

document.getElementById('btnLogout').addEventListener('click', logout);

document.querySelectorAll('.nav-btn').forEach((btn) => {
  btn.addEventListener('click', () => switchView(btn.dataset.view));
});

document.getElementById('btnQuickInvoice').addEventListener('click', () => {
  switchView('facturacion');
  setStep(1);
});

document.getElementById('filterStatus').addEventListener('change', renderDashboard);

document.getElementById('btnExportCsv').addEventListener('click', () => {
  const headers = ['Folio,UUID,Cliente,RFC,Fecha,Total,Saldo,Estatus'];
  const lines = state.report.map((i) => [i.id, i.uuid, `"${i.clientName}"`, i.rfc, i.date, i.total, i.balance, i.status].join(','));
  const blob = new Blob([headers.concat(lines).join('\n')], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = 'reporte_facturacion.csv';
  a.click();
  URL.revokeObjectURL(url);
  showToast('Reporte CSV exportado.', 'success');
});

document.getElementById('toStep2').addEventListener('click', () => setStep(2));
document.getElementById('backToStep1').addEventListener('click', () => setStep(1));
document.getElementById('toStep3').addEventListener('click', () => setStep(3));
document.getElementById('backToStep2').addEventListener('click', () => setStep(2));

document.getElementById('btnAddConcept').addEventListener('click', () => {
  const baseProd = state.products[1] || state.products[0];
  state.concepts.push({
    productId: baseProd.id,
    desc: baseProd.desc,
    qty: '',
    price: '',
    discount: '',
    ivaRate: 16,
    retRate: 1.25
  });
  renderConcepts();
});

document.getElementById('invoiceForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  if (!canOperateInvoices()) return showToast('Tu perfil no tiene permisos para emitir facturas.', 'warn');

  const client = state.clients.find((c) => String(c.id) === String(document.getElementById('invClient').value));
  if (!client) return showToast('Selecciona un cliente.', 'warn');

  const body = {
    idSerie: Number(document.getElementById('invSerie').value),
    idCliente: client.id,
    usoCfdi: document.getElementById('invUsoCfdi').value,
    formaPago: document.getElementById('invFormaPago').value,
    metodoPago: document.getElementById('invMetodoPago').value,
    correoEnvio: document.getElementById('invEmail').value,
    conceptos: state.concepts.map((c) => ({
      idProducto: c.productId || null,
      descripcion: c.desc,
      cantidad: Number(c.qty || 0),
      precioUnitario: Number(c.price || 0),
      descuento: Number(c.discount || 0),
      tasaIva: Number(c.ivaRate || 0),
      tasaRetencion: Number(c.retRate || 0)
    }))
  };

  const btn = document.getElementById('btnStampInvoice');
  btn.disabled = true;
  const factura = await api('/facturas', { method: 'POST', body: JSON.stringify(body) });
  btn.disabled = false;
  if (!factura) return;

  // Mientras se conecta el módulo de Comprobantes, se agrega a la lista local para verla ahí
  state.invoices.unshift({
    id: factura.folio,
    uuid: factura.uuid,
    clientName: client.name,
    rfc: client.rfc,
    date: new Date().toISOString().slice(0, 10),
    total: factura.total,
    balance: factura.estado === 'PAGADA' ? 0 : factura.total,
    status: factura.estado
  });

  const sentEmail = document.getElementById('chkSendEmail').checked ? ` y enviado a ${body.correoEnvio}` : '';
  logAudit('EMISION_CFDI', `Factura ${factura.folio} timbrada por ${currency(factura.total)}${sentEmail}.`);
  showToast(`Factura ${factura.folio} timbrada correctamente${sentEmail}.`, 'success');

  loadCatalogs();
  setStep(1);
  switchView('comprobantes');
  renderInvoices();
  renderDashboard();
});

document.getElementById('closePayModal').addEventListener('click', () => {
  const modal = document.getElementById('paymentModal');
  modal.classList.add('hidden');
  modal.classList.remove('flex');
});

document.getElementById('paymentForm').addEventListener('submit', (e) => {
  e.preventDefault();
  if (!canOperateInvoices()) return showToast('Sin permisos para registrar pagos.', 'warn');
  const id = document.getElementById('payInvoiceId').value;
  const amount = Number(document.getElementById('payAmount').value);
  const inv = state.invoices.find((x) => x.id === id);
  if (!inv || amount <= 0 || amount > inv.balance) return showToast('Monto de pago inválido.', 'warn');

  inv.balance = Number((inv.balance - amount).toFixed(2));
  if (inv.balance === 0) inv.status = 'PAGADA';

  logAudit('COMPLEMENTO_PAGO', `Pago de ${currency(amount)} registrado en ${inv.id}. Saldo restante: ${currency(inv.balance)}.`);
  showToast(`Pago aplicado a ${inv.id}.`, 'success');
  document.getElementById('closePayModal').click();
  renderInvoices();
  renderDashboard();
});

document.getElementById('clientForm').addEventListener('submit', (e) => {
  e.preventDefault();
  if (!canOperateInvoices()) return showToast('Sin permisos para agregar clientes.', 'warn');
  state.clients.push({
    id: Date.now(),
    rfc: document.getElementById('cliRfc').value.trim().toUpperCase(),
    name: document.getElementById('cliName').value.trim(),
    regimen: document.getElementById('cliRegimen').value.trim(),
    cp: document.getElementById('cliCp').value.trim(),
    email: document.getElementById('cliEmail').value.trim()
  });
  logAudit('ALTA_CLIENTE', `Cliente ${document.getElementById('cliName').value.trim()} registrado.`);
  e.target.reset();
  renderCatalogs();
  populateClientSelect();
  showToast('Cliente fiscal guardado.', 'success');
});

document.getElementById('productForm').addEventListener('submit', (e) => {
  e.preventDefault();
  if (!canOperateInvoices()) return showToast('Sin permisos para agregar productos.', 'warn');
  state.products.push({
    id: Date.now(),
    sat: document.getElementById('prodSat').value.trim(),
    unit: document.getElementById('prodUnit').value.trim().toUpperCase(),
    desc: document.getElementById('prodDesc').value.trim(),
    price: Number(document.getElementById('prodPrice').value),
    iva: Number(document.getElementById('prodIva').value)
  });
  logAudit('ALTA_PRODUCTO', `Producto "${document.getElementById('prodDesc').value.trim()}" registrado.`);
  e.target.reset();
  renderCatalogs();
  showToast('Producto/servicio guardado.', 'success');
});

document.getElementById('userForm').addEventListener('submit', (e) => {
  e.preventDefault();
  if (!hasRole(['Administrador'])) return showToast('Solo el Administrador puede crear usuarios.', 'warn');

  const email = document.getElementById('usrEmail').value.trim().toLowerCase();
  if (state.users.some((u) => u.email.toLowerCase() === email)) {
    return showToast('Ya existe un usuario con ese correo.', 'warn');
  }

  const newUser = {
    id: Date.now(),
    name: document.getElementById('usrName').value.trim(),
    email,
    role: document.getElementById('usrRole').value,
    pass: document.getElementById('usrPass').value,
    active: true
  };
  state.users.push(newUser);
  logAudit('ALTA_USUARIO', `Se creó el usuario ${newUser.email} con rol ${newUser.role}.`);
  e.target.reset();
  renderUsers();
  showToast(`Usuario ${newUser.name} creado correctamente.`, 'success');
});

// Restaurar sesión activa si se recarga la pestaña
(() => {
  const saved = sessionStorage.getItem('facturpro_session');
  if (saved) {
    try {
      const parsed = JSON.parse(saved);
      if (parsed.token && parsed.user) {
        state.token = parsed.token;
        state.currentUser = parsed.user;
        enterApp();
      }
    } catch (_) {
      sessionStorage.removeItem('facturpro_session');
    }
  }
})();