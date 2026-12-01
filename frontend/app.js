/**
 * Configuración dinámica de API para entorno local y Azure App Service.
 */
const PROD_API_URL = "https://facturpro-api-2026-duh6athnhxbpfzc7.eastus-01.azurewebsites.net/api";
const IS_LOCAL_HOST = ['localhost', '127.0.0.1'].includes(window.location.hostname);
const API_URL = IS_LOCAL_HOST ? 'http://localhost:5219/api' : PROD_API_URL;

const state = {
  currentUser: null,
  token: null,
  report: [],
  series: [],
  currentView: 'dashboard',
  currentStep: 1,
  users: [],
  clients: [],
  products: [],
  concepts: [],
  invoices: [],
  audit: []
};

const VIEW_PERMISSIONS = {
  dashboard: ['Administrador', 'Facturista', 'Consulta'],
  facturacion: ['Administrador', 'Facturista'],
  comprobantes: ['Administrador', 'Facturista', 'Consulta'],
  catalogos: ['Administrador', 'Facturista'],
  administracion: ['Administrador']
};

const currency = (n) => new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' }).format(Number(n || 0));
const escapeHtml = (str) => String(str ?? '').replace(/[&<>"']/g, (m) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[m]));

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
  setTimeout(() => el.remove(), 4000);
}

function hasRole(allowedRoles) {
  if (!state.currentUser) return false;
  return allowedRoles.includes(state.currentUser.role);
}

function canOperateInvoices() {
  return hasRole(['Administrador', 'Facturista']);
}

/* ==================== MOTOR DE VALIDACIÓN EN TIEMPO REAL ==================== */

const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;
const RFC_REGEX = /^[A-ZÑ&]{3,4}\d{6}[A-Z0-9]{3}$/;

function setFieldError(input, errorMessage) {
  if (!input) return true;
  const parent = input.parentElement;
  let errEl = parent ? parent.querySelector(':scope > .field-error') : null;

  if (errorMessage) {
    input.classList.add('input-invalid');
    input.setAttribute('aria-invalid', 'true');
    if (parent) {
      if (!errEl) {
        errEl = document.createElement('p');
        errEl.className = 'field-error';
        parent.appendChild(errEl);
      }
      errEl.textContent = errorMessage;
    }
    return false;
  }

  input.classList.remove('input-invalid');
  input.removeAttribute('aria-invalid');
  if (errEl) errEl.remove();
  return true;
}

function clearFormErrors(formEl) {
  if (!formEl) return;
  formEl.querySelectorAll('.input-invalid').forEach((el) => {
    el.classList.remove('input-invalid');
    el.removeAttribute('aria-invalid');
  });
  formEl.querySelectorAll('.field-error').forEach((el) => el.remove());
}

function validateStrictDecimal(rawVal, { required = true, min = 0, max = null, allowZero = true, label = 'Este campo' } = {}) {
  const str = String(rawVal ?? '').trim();
  if (str === '') {
    return required ? `${label} es obligatorio.` : '';
  }
  if (str.startsWith('-')) {
    return `${label} no permite valores negativos.`;
  }
  if (/[a-zA-ZáéíóúÁÉÍÓÚñÑ]/.test(str)) {
    return `${label} solo acepta números (sin letras).`;
  }
  if (!/^\d+(\.\d{1,2})?$/.test(str)) {
    return `Ingresa un número válido con hasta 2 decimales.`;
  }
  const num = Number(str);
  if (!allowZero && num <= 0) {
    return `${label} debe ser mayor a 0.`;
  }
  if (num < min) {
    return `${label} debe ser al menos ${min}.`;
  }
  if (max !== null && num > max) {
    return `${label} no puede exceder ${currency(max)}.`;
  }
  return '';
}

function validateStrictRate(rawVal, label) {
  const str = String(rawVal ?? '').trim();
  if (str === '') return `${label} es obligatorio.`;
  if (str.startsWith('-')) return `${label} no puede ser negativo.`;
  if (/[a-zA-ZáéíóúÁÉÍÓÚñÑ]/.test(str)) return `${label} solo acepta números.`;
  if (!/^\d+(\.\d{1,2})?$/.test(str)) return `Formato inválido (máx. 2 decimales).`;
  const num = Number(str);
  if (num < 0 || num > 100) return `${label} debe estar entre 0 y 100%.`;
  return '';
}

function validateDigitsExact(rawVal, exactLen, label) {
  const str = String(rawVal ?? '').trim();
  if (str === '') return `${label} es obligatorio.`;
  if (str.startsWith('-')) return `${label} no permite valores negativos.`;
  if (!/^\d+$/.test(str)) return `${label} solo acepta dígitos numéricos (sin texto).`;
  if (str.length !== exactLen) return `${label} debe tener exactamente ${exactLen} dígitos.`;
  return '';
}

function validateEmailValue(rawVal, required = true) {
  const str = String(rawVal ?? '').trim();
  if (str === '') return required ? 'El correo electrónico es obligatorio.' : '';
  if (!EMAIL_REGEX.test(str)) return 'Ingresa un correo electrónico válido (ej. nombre@dominio.mx).';
  return '';
}

function validateRfcValue(rawVal) {
  const str = String(rawVal ?? '').trim().toUpperCase();
  if (str === '') return 'El RFC es obligatorio.';
  if (!/^[A-ZÑ&0-9]+$/.test(str)) return 'El RFC solo admite letras mayúsculas y números.';
  if (str.length < 12 || str.length > 13) return 'El RFC debe tener 12 (persona moral) o 13 (física) caracteres.';
  if (!RFC_REGEX.test(str)) return 'Estructura de RFC inválida (ej. XAXX010101000).';
  return '';
}

function validateStrongPassword(rawVal) {
  const str = String(rawVal ?? '');
  if (str.length === 0) return 'La contraseña inicial es obligatoria.';
  if (str.length < 8) return 'Mínimo 8 caracteres.';
  if (!/[A-ZÁÉÍÓÚÑ]/.test(str)) return 'Incluye al menos una letra mayúscula.';
  if (!/[a-záéíóúñ]/.test(str)) return 'Incluye al menos una letra minúscula.';
  if (!/\d/.test(str)) return 'Incluye al menos un número.';
  if (!/[^A-Za-z0-9ÁÉÍÓÚáéíóúÑñ\s]/.test(str)) return 'Incluye al menos un carácter especial (ej. *, #, @, !).';
  return '';
}

function forceUppercaseInput(input) {
  const start = input.selectionStart;
  const end = input.selectionEnd;
  const upper = input.value.toUpperCase();
  if (input.value !== upper) {
    input.value = upper;
    if (start !== null && end !== null) input.setSelectionRange(start, end);
  }
}

function bindLiveValidation(inputId, validatorFn, { uppercase = false } = {}) {
  const el = document.getElementById(inputId);
  if (!el) return () => true;
  const run = () => {
    if (uppercase) forceUppercaseInput(el);
    const msg = validatorFn(el.value, el);
    return setFieldError(el, msg);
  };
  el.addEventListener('input', run);
  el.addEventListener('blur', run);
  return run;
}

// Validadores individuales de todos los formularios estáticos
const validators = {
  loginEmail: bindLiveValidation('loginEmail', (v) => validateEmailValue(v, true)),
  loginPassword: bindLiveValidation('loginPassword', (v) => (String(v).length === 0 ? 'Ingresa tu contraseña.' : '')),

  invEmail: bindLiveValidation('invEmail', (v) => validateEmailValue(v, true)),

  payAmount: bindLiveValidation('payAmount', (v) => {
    const id = Number(document.getElementById('payInvoiceId').value);
    const inv = state.invoices.find((x) => x.dbId === id);
    const maxSaldo = inv ? Number(inv.balance) : null;
    return validateStrictDecimal(v, {
      required: true,
      allowZero: false,
      max: maxSaldo,
      label: 'El monto a abonar'
    });
  }),

  cliRfc: bindLiveValidation('cliRfc', (v) => validateRfcValue(v), { uppercase: true }),
  cliName: bindLiveValidation('cliName', (v) => (v.trim().length < 3 ? 'La razón social debe tener al menos 3 caracteres.' : '')),
  cliRegimen: bindLiveValidation('cliRegimen', (v) => validateDigitsExact(v, 3, 'El régimen fiscal')),
  cliCp: bindLiveValidation('cliCp', (v) => validateDigitsExact(v, 5, 'El código postal')),
  cliEmail: bindLiveValidation('cliEmail', (v) => {
    const baseErr = validateEmailValue(v, true);
    if (baseErr) return baseErr;
    const lower = String(v ?? '').trim().toLowerCase();
    if (state.clients.some((c) => String(c.email || '').toLowerCase() === lower)) {
      return 'Este correo ya pertenece a otro cliente registrado.';
    }
    if (
      (state.currentUser && String(state.currentUser.email || '').toLowerCase() === lower) ||
      state.users.some((u) => String(u.email || '').toLowerCase() === lower)
    ) {
      return 'No se puede asignar el correo de un usuario interno del sistema.';
    }
    return '';
  }),

  prodSat: bindLiveValidation('prodSat', (v) => {
    const str = String(v ?? '').trim();
    if (str === '') return 'La clave SAT es obligatoria.';
    if (str.startsWith('-')) return 'La clave SAT no permite valores negativos.';
    if (!/^\d+$/.test(str)) return 'La clave SAT solo acepta dígitos numéricos (sin texto).';
    if (str.length < 6 || str.length > 8) return 'La clave SAT debe tener entre 6 y 8 dígitos (ej. 81111500).';
    return '';
  }),
  prodUnit: bindLiveValidation('prodUnit', (v) => {
    const str = String(v ?? '').trim().toUpperCase();
    if (str === '') return 'La clave de unidad es obligatoria.';
    if (!/^[A-Z0-9]{2,5}$/.test(str)) return 'Usa de 2 a 5 caracteres alfanuméricos (ej. E48, H87).';
    return '';
  }, { uppercase: true }),
  prodDesc: bindLiveValidation('prodDesc', (v) => (v.trim().length < 3 ? 'La descripción debe tener al menos 3 caracteres.' : '')),
  prodPrice: bindLiveValidation('prodPrice', (v) => validateStrictDecimal(v, { required: true, allowZero: true, label: 'El precio unitario' })),
  prodIva: bindLiveValidation('prodIva', (v) => validateStrictRate(v, 'El IVA %')),

  usrName: bindLiveValidation('usrName', (v) => (v.trim().length < 3 ? 'El nombre completo debe tener al menos 3 caracteres.' : '')),
  usrEmail: bindLiveValidation('usrEmail', (v) => validateEmailValue(v, true)),
  usrPass: bindLiveValidation('usrPass', (v) => validateStrongPassword(v))
};

function validateConceptField(idx, field, inputEl) {
  const c = state.concepts[idx];
  if (!c || !inputEl) return true;
  const raw = String(inputEl.value ?? '');

  let err = '';
  if (field === 'productId') {
    const exists = state.products.some((p) => Number(p.id) === Number(raw));
    if (!raw || !exists) err = 'Selecciona un producto o servicio del catálogo.';
  } else if (field === 'qty') {
    err = validateStrictDecimal(raw, { required: true, allowZero: false, label: 'La cantidad' });
  } else if (field === 'price') {
    err = validateStrictDecimal(raw, { required: true, allowZero: true, label: 'El precio' });
  } else if (field === 'discount') {
    const bruto = Math.max(0, Number(c.qty || 0) * Number(c.price || 0));
    err = validateStrictDecimal(raw, { required: false, allowZero: true, max: bruto, label: 'El descuento' });
  } else if (field === 'ivaRate') {
    err = validateStrictRate(raw, 'El IVA');
  } else if (field === 'retRate') {
    err = validateStrictRate(raw, 'La retención');
  }

  return setFieldError(inputEl, err);
}

function validateAllConcepts() {
  if (state.concepts.length === 0) {
    showToast('Agrega al menos un concepto a la factura.', 'warn');
    return false;
  }
  let allValid = true;
  let firstInvalid = null;
  document.querySelectorAll('.concept-select, .concept-input').forEach((inp) => {
    const idx = Number(inp.dataset.idx);
    const field = inp.dataset.field;
    const ok = validateConceptField(idx, field, inp);
    if (!ok) {
      allValid = false;
      if (!firstInvalid) firstInvalid = inp;
    }
  });
  if (firstInvalid) firstInvalid.focus();
  return allValid;
}

function validateStep1() {
  const serieEl = document.getElementById('invSerie');
  const clientEl = document.getElementById('invClient');
  const metodoEl = document.getElementById('invMetodoPago');
  const formaEl = document.getElementById('invFormaPago');

  const okSerie = setFieldError(serieEl, serieEl.value ? '' : 'Selecciona una serie activa.');
  const okClient = setFieldError(clientEl, clientEl.value ? '' : 'Selecciona un cliente receptor.');

  let errForma = '';
  if (metodoEl.value === 'PPD' && formaEl.value !== '99') {
    errForma = 'Con PPD la forma de pago debe ser 99 - Por definir.';
  } else if (metodoEl.value === 'PUE' && formaEl.value === '99') {
    errForma = 'Con PUE selecciona una forma de pago distinta a 99.';
  }
  const okForma = setFieldError(formaEl, errForma);
  const okEmail = validators.invEmail();
  return okSerie && okClient && okForma && okEmail;
}

/* ==================== COMUNICACIÓN CON LA API ==================== */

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
    showToast('Tu sesión expiró. Inicia sesión nuevamente.', 'warn');
    logout();
    return null;
  }
  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    showToast(data.mensaje || 'Ocurrió un error al procesar la solicitud.', 'warn');
    return null;
  }
  return data;
}

async function downloadComprobante(dbId, folio, formato) {
  const ext = formato === 'pdf' ? 'pdf' : 'xml';
  try {
    const res = await fetch(`${API_URL}/facturas/${dbId}/${ext}`, {
      method: 'GET',
      headers: { Authorization: `Bearer ${state.token}` }
    });
    if (res.status === 401) {
      showToast('Tu sesión expiró. Inicia sesión nuevamente.', 'warn');
      logout();
      return;
    }
    if (!res.ok) {
      const errData = await res.json().catch(() => ({}));
      showToast(errData.mensaje || `No se pudo descargar el archivo ${ext.toUpperCase()}.`, 'warn');
      return;
    }
    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${folio}.${ext}`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
    showToast(`${ext.toUpperCase()} de ${folio} descargado correctamente.`, 'success');
  } catch (_) {
    showToast(`Error de conexión al descargar el ${ext.toUpperCase()}.`, 'warn');
  }
}

/* ==================== AUTENTICACIÓN Y GUARDIA DE ROLES ==================== */

async function login(email, password) {
  let res;
  try {
    res = await fetch(`${API_URL}/api/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password })
    });
  } catch (_) {
    return { ok: false, message: 'No se pudo conectar con el servidor. Verifica que la API esté activa.' };
  }

  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    return { ok: false, message: data.mensaje || 'Error al iniciar sesión.' };
  }

  const user = data.usuario;
  state.token = data.token;
  state.currentUser = { id: user.id, name: user.nombre, email: user.email, role: user.rol };
  sessionStorage.setItem('facturpro_session', JSON.stringify({ token: state.token, user: state.currentUser }));
  enterApp();
  return { ok: true };
}

function openSidebar() {
  const sidebar = document.getElementById('appSidebar');
  const backdrop = document.getElementById('sidebarBackdrop');
  const openBtn = document.getElementById('btnOpenSidebar');
  if (!sidebar || !backdrop) return;
  sidebar.classList.remove('-translate-x-full');
  sidebar.classList.add('translate-x-0');
  backdrop.classList.remove('hidden');
  if (openBtn) openBtn.setAttribute('aria-expanded', 'true');
}

function closeSidebar() {
  const sidebar = document.getElementById('appSidebar');
  const backdrop = document.getElementById('sidebarBackdrop');
  const openBtn = document.getElementById('btnOpenSidebar');
  if (!sidebar || !backdrop) return;
  sidebar.classList.add('-translate-x-full');
  sidebar.classList.remove('translate-x-0');
  backdrop.classList.add('hidden');
  if (openBtn) openBtn.setAttribute('aria-expanded', 'false');
}

function logout() {
  closeSidebar();
  state.currentUser = null;
  state.token = null;
  sessionStorage.removeItem('facturpro_session');
  document.getElementById('appShell').classList.add('hidden');
  document.getElementById('loginScreen').classList.remove('hidden');
  const loginForm = document.getElementById('loginForm');
  loginForm.reset();
  clearFormErrors(loginForm);
  document.getElementById('loginError').classList.add('hidden');
}

function enterApp() {
  document.getElementById('loginScreen').classList.add('hidden');
  document.getElementById('appShell').classList.remove('hidden');

  document.getElementById('sessionUserName').textContent = state.currentUser.name;
  document.getElementById('sessionUserEmail').textContent = state.currentUser.email;
  document.getElementById('sessionRoleBadge').textContent = state.currentUser.role;

  document.querySelectorAll('[data-roles]').forEach((el) => {
    const allowed = el.dataset.roles.split(',').map((r) => r.trim());
    el.classList.toggle('hidden', !hasRole(allowed));
  });

  if (canOperateInvoices()) loadCatalogs();
  renderConcepts();
  renderDashboard();
  renderInvoices();
  renderCatalogs();
  switchView('dashboard');
}

function switchView(viewName) {
  const allowed = VIEW_PERMISSIONS[viewName] || [];
  if (!hasRole(allowed)) {
    showToast('Tu perfil no tiene permisos para acceder a este módulo.', 'warn');
    return;
  }

  state.currentView = viewName;
  closeSidebar();
  if (viewName === 'administracion') {
    renderUsers();
    renderAudit();
  }
  Object.keys(VIEW_PERMISSIONS).forEach((v) => {
    document.getElementById(`view-${v}`).classList.toggle('hidden', v !== viewName);
  });

  document.querySelectorAll('.nav-btn').forEach((btn) => {
    const active = btn.dataset.view === viewName;
    const isHidden = btn.classList.contains('hidden');
    btn.className = `${isHidden ? 'hidden ' : ''}nav-btn w-full min-w-0 flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium ${
      active ? 'bg-blue-700 text-white' : 'text-slate-300 hover:bg-slate-800 hover:text-white'
    }`;
  });

  const meta = {
    dashboard: ['Tablero y Reportes', 'Resumen acumulado de ventas, cobranza, saldos pendientes y exportación'],
    facturacion: ['Emitir Factura CFDI 4.0', 'Captura fiscal, validación de importes y certificación electrónica'],
    comprobantes: ['Facturas y Pagos', 'Descarga de XML y PDF oficiales, registro de abonos y cancelaciones'],
    catalogos: ['Clientes y Productos', 'Administración de receptores fiscales y claves de producto SAT'],
    administracion: ['Usuarios y Bitácora', 'Gestión de cuentas internas, perfiles de acceso y auditoría']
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
      <td data-label="Folio" class="py-2.5 px-3 font-mono font-medium">${escapeHtml(inv.id)}</td>
      <td data-label="Cliente (RFC)" class="py-2.5 px-3"><span>${escapeHtml(inv.clientName)} <span class="text-xs text-slate-400">(${escapeHtml(inv.rfc)})</span></span></td>
      <td data-label="Fecha" class="py-2.5 px-3">${escapeHtml(inv.date)}</td>
      <td data-label="Total" class="py-2.5 px-3 text-right font-medium">${currency(inv.total)}</td>
      <td data-label="Saldo pendiente" class="py-2.5 px-3 text-right ${inv.balance > 0 ? 'text-amber-700 font-semibold' : 'text-slate-500'}">${currency(inv.balance)}</td>
      <td data-label="Estatus" class="py-2.5 px-3"><span class="px-2 py-0.5 rounded-full text-xs font-medium ${badgeMap[inv.status] || 'bg-slate-100'}">${escapeHtml(inv.status)}</span></td>
    </tr>
  `).join('');

  const kpi = data.indicadores;
  document.getElementById('kpiVentas').textContent = currency(kpi.ventas);
  document.getElementById('kpiCobranza').textContent = currency(kpi.cobranza);
  document.getElementById('kpiPendiente').textContent = currency(kpi.pendiente);
  document.getElementById('kpiTimbrados').textContent = String(kpi.timbrados);
}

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

  if (state.concepts.length === 0 && state.products[0]) {
    state.concepts.push(newConcept(state.products[0]));
  }
  renderConcepts();
}

function newConcept(prod) {
  return {
    productId: prod.id,
    desc: prod.desc,
    qty: '1',
    price: String(prod.price),
    discount: '0',
    ivaRate: String(prod.iva ?? 16),
    retRate: '0'
  };
}

function populateSeriesSelect() {
  document.getElementById('invSerie').innerHTML = state.series.map((s) =>
    `<option value="${s.id}">Serie ${escapeHtml(s.serie)} — Folio #${s.siguienteFolio} (${escapeHtml(s.descripcion || '')})</option>`
  ).join('');
}

function populateClientSelect() {
  const sel = document.getElementById('invClient');
  sel.innerHTML = state.clients.map((c) => `<option value="${c.id}">${escapeHtml(c.name)} (${escapeHtml(c.rfc)})</option>`).join('');
  if (state.clients[0]) {
    const emailInput = document.getElementById('invEmail');
    emailInput.value = state.clients[0].email;
    setFieldError(emailInput, '');
  }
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

function safePositiveNumber(val) {
  const n = Number(val);
  return Number.isFinite(n) && n >= 0 ? n : 0;
}

function calculateTotals() {
  let subtotal = 0;
  let descuentos = 0;
  let iva = 0;
  let retenciones = 0;

  state.concepts.forEach((item) => {
    const bruto = safePositiveNumber(item.qty) * safePositiveNumber(item.price);
    const desc = Math.min(safePositiveNumber(item.discount), bruto);
    const base = Math.max(0, bruto - desc);
    subtotal += bruto;
    descuentos += desc;
    iva += base * (safePositiveNumber(item.ivaRate) / 100);
    retenciones += base * (safePositiveNumber(item.retRate) / 100);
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
  const bruto = safePositiveNumber(c.qty) * safePositiveNumber(c.price);
  const desc = Math.min(safePositiveNumber(c.discount), bruto);
  const base = Math.max(0, bruto - desc);
  return base + base * (safePositiveNumber(c.ivaRate) / 100) - base * (safePositiveNumber(c.retRate) / 100);
}

function renderConcepts() {
  const tbody = document.getElementById('conceptsBody');
  tbody.innerHTML = state.concepts.map((c, idx) => {
    const importe = conceptImporte(c);
    const productOptions = state.products.length > 0
      ? state.products.map((p) => {
          const selected = Number(p.id) === Number(c.productId) ? 'selected' : '';
          return `<option value="${p.id}" ${selected}>${escapeHtml(p.desc)} — ${currency(p.price)} (${escapeHtml(p.unit)})</option>`;
        }).join('')
      : '<option value="">Sin productos en el catálogo</option>';

    return `
      <tr class="concept-row align-top">
        <td data-label="Producto / Servicio" class="concept-field concept-col-product p-2">
          <div>
            <select data-idx="${idx}" data-field="productId" class="concept-select w-full border border-slate-300 rounded px-2 py-1.5 md:py-1 text-xs bg-white">
              ${productOptions}
            </select>
          </div>
        </td>
        <td data-label="Cantidad" class="concept-field concept-col-qty p-2">
          <div>
            <input data-idx="${idx}" data-field="qty" type="text" inputmode="decimal" value="${escapeHtml(c.qty)}" placeholder="1" class="concept-input w-full border border-slate-300 rounded px-2 py-1.5 md:py-1 text-xs text-right bg-white" />
          </div>
        </td>
        <td data-label="Precio unit. ($)" class="concept-field concept-col-price p-2">
          <div>
            <input data-idx="${idx}" data-field="price" type="text" inputmode="decimal" value="${escapeHtml(c.price)}" placeholder="0.00" class="concept-input w-full border border-slate-300 rounded px-2 py-1.5 md:py-1 text-xs text-right bg-white" />
          </div>
        </td>
        <td data-label="Descuento ($)" class="concept-field concept-col-discount p-2">
          <div>
            <input data-idx="${idx}" data-field="discount" type="text" inputmode="decimal" value="${escapeHtml(c.discount)}" placeholder="0.00" class="concept-input w-full border border-slate-300 rounded px-2 py-1.5 md:py-1 text-xs text-right bg-white" />
          </div>
        </td>
        <td data-label="IVA %" class="concept-field concept-col-iva p-2">
          <div>
            <input data-idx="${idx}" data-field="ivaRate" type="text" inputmode="decimal" value="${escapeHtml(c.ivaRate)}" placeholder="16" class="concept-input w-full border border-slate-300 rounded px-2 py-1.5 md:py-1 text-xs text-right bg-white" />
          </div>
        </td>
        <td data-label="Ret. %" class="concept-field concept-col-ret p-2">
          <div>
            <input data-idx="${idx}" data-field="retRate" type="text" inputmode="decimal" value="${escapeHtml(c.retRate)}" placeholder="0" class="concept-input w-full border border-slate-300 rounded px-2 py-1.5 md:py-1 text-xs text-right bg-white" />
          </div>
        </td>
        <td id="conceptImporte-${idx}" data-label="Importe" class="concept-col-importe p-2 pt-3 text-right font-semibold md:font-medium text-xs whitespace-nowrap">${currency(importe)}</td>
        <td class="concept-col-remove p-2 pt-3 text-center">
          ${state.concepts.length > 1 ? `<button type="button" data-remove="${idx}" class="btn-remove-concept px-2.5 py-1 md:p-0 rounded border border-rose-200 bg-rose-50 md:bg-transparent md:border-0 text-rose-600 hover:underline text-xs font-medium">Quitar</button>` : ''}
        </td>
      </tr>
    `;
  }).join('');

  document.querySelectorAll('.concept-select').forEach((sel) => {
    const handleProductSelect = (e) => {
      const idx = Number(e.target.dataset.idx);
      const prod = state.products.find((p) => Number(p.id) === Number(e.target.value));
      if (prod && state.concepts[idx]) {
        state.concepts[idx].productId = prod.id;
        state.concepts[idx].desc = prod.desc;
        state.concepts[idx].price = String(prod.price);
        state.concepts[idx].ivaRate = String(prod.iva ?? 16);

        const priceInp = tbody.querySelector(`input[data-idx="${idx}"][data-field="price"]`);
        const ivaInp = tbody.querySelector(`input[data-idx="${idx}"][data-field="ivaRate"]`);
        const discInp = tbody.querySelector(`input[data-idx="${idx}"][data-field="discount"]`);
        if (priceInp) {
          priceInp.value = state.concepts[idx].price;
          validateConceptField(idx, 'price', priceInp);
        }
        if (ivaInp) {
          ivaInp.value = state.concepts[idx].ivaRate;
          validateConceptField(idx, 'ivaRate', ivaInp);
        }
        if (discInp) validateConceptField(idx, 'discount', discInp);
      }
      validateConceptField(idx, 'productId', e.target);
      document.getElementById(`conceptImporte-${idx}`).textContent = currency(conceptImporte(state.concepts[idx]));
      calculateTotals();
    };

    sel.addEventListener('change', handleProductSelect);
    sel.addEventListener('blur', handleProductSelect);
  });

  document.querySelectorAll('.concept-input').forEach((inp) => {
    const handleConceptChange = (e) => {
      const idx = Number(e.target.dataset.idx);
      const field = e.target.dataset.field;
      state.concepts[idx][field] = e.target.value;
      validateConceptField(idx, field, e.target);

      if (field === 'qty' || field === 'price') {
        const discountInput = tbody.querySelector(`input[data-idx="${idx}"][data-field="discount"]`);
        if (discountInput) validateConceptField(idx, 'discount', discountInput);
      }

      document.getElementById(`conceptImporte-${idx}`).textContent = currency(conceptImporte(state.concepts[idx]));
      calculateTotals();
    };

    inp.addEventListener('input', handleConceptChange);
    inp.addEventListener('blur', handleConceptChange);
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
    <p><strong>Serie y Folio:</strong> ${escapeHtml(document.getElementById('invSerie').selectedOptions[0]?.text || '')}</p>
    <p><strong>Receptor:</strong> ${escapeHtml(client?.name || '')} (${escapeHtml(client?.rfc || '')}) • Régimen ${escapeHtml(client?.regimen || '')} • C.P. ${escapeHtml(client?.cp || '')}</p>
    <p><strong>Método / Forma:</strong> ${escapeHtml(document.getElementById('invMetodoPago').value)} / ${escapeHtml(document.getElementById('invFormaPago').value)} • Uso CFDI ${escapeHtml(document.getElementById('invUsoCfdi').value)}</p>
    <p><strong>Correo receptor:</strong> ${escapeHtml(document.getElementById('invEmail').value.trim())}</p>
    <p><strong>Conceptos registrados:</strong> ${state.concepts.length} partida(s)</p>
    <p class="text-base font-bold text-blue-700 pt-1">Total a certificar: ${currency(totals.total)}</p>
  `;
}

async function renderInvoices() {
  const facturas = await api('/facturas');
  if (!facturas) return;

  state.invoices = facturas.map((f) => ({
    dbId: f.id,
    id: f.folio,
    uuid: f.uuid || '',
    clientName: f.cliente,
    rfc: f.rfc,
    date: f.fecha.slice(0, 10),
    total: f.total,
    balance: f.saldo,
    status: f.estado
  }));

  const writeAllowed = canOperateInvoices();
  document.getElementById('invoicesTableBody').innerHTML = state.invoices.map((inv) => `
    <tr>
      <td data-label="Folio / UUID" class="py-2.5 px-3">
        <div class="min-w-0">
          <div class="font-mono font-semibold">${escapeHtml(inv.id)}</div>
          <div class="text-[11px] text-slate-400 font-mono max-w-[180px] sm:max-w-[260px] truncate ml-auto md:ml-0" title="${escapeHtml(inv.uuid)}">${escapeHtml(inv.uuid)}</div>
        </div>
      </td>
      <td data-label="Receptor" class="py-2.5 px-3 break-words">${escapeHtml(inv.clientName)}</td>
      <td data-label="Total" class="py-2.5 px-3 text-right font-medium">${currency(inv.total)}</td>
      <td data-label="Saldo" class="py-2.5 px-3 text-right">${currency(inv.balance)}</td>
      <td data-label="Estatus" class="py-2.5 px-3 text-xs font-semibold">${escapeHtml(inv.status)}</td>
      <td data-label="Acciones" class="py-2.5 px-3 text-right cell-actions">
        <div class="inline-flex flex-wrap items-center justify-end gap-1.5 md:gap-2">
          <button type="button" data-id="${inv.dbId}" data-folio="${escapeHtml(inv.id)}" class="btn-xml px-2.5 py-1 md:p-0 rounded border border-blue-200 bg-blue-50 md:bg-transparent md:border-0 text-xs font-medium text-blue-700 hover:underline">XML</button>
          <button type="button" data-id="${inv.dbId}" data-folio="${escapeHtml(inv.id)}" class="btn-pdf px-2.5 py-1 md:p-0 rounded border border-indigo-200 bg-indigo-50 md:bg-transparent md:border-0 text-xs font-medium text-indigo-700 hover:underline">PDF</button>
          ${writeAllowed && inv.status !== 'CANCELADA' && inv.balance > 0 ? `<button type="button" data-pay="${inv.dbId}" class="btn-pay px-2.5 py-1 md:p-0 rounded border border-emerald-200 bg-emerald-50 md:bg-transparent md:border-0 text-xs font-medium text-emerald-700 hover:underline">Abonar</button>` : ''}
          ${writeAllowed && inv.status !== 'CANCELADA' ? `<button type="button" data-cancel="${inv.dbId}" class="btn-cancel px-2.5 py-1 md:p-0 rounded border border-rose-200 bg-rose-50 md:bg-transparent md:border-0 text-xs font-medium text-rose-600 hover:underline">Cancelar</button>` : ''}
        </div>
      </td>
    </tr>
  `).join('');

  document.querySelectorAll('.btn-xml').forEach((b) => {
    b.addEventListener('click', () => downloadComprobante(Number(b.dataset.id), b.dataset.folio, 'xml'));
  });

  document.querySelectorAll('.btn-pdf').forEach((b) => {
    b.addEventListener('click', () => downloadComprobante(Number(b.dataset.id), b.dataset.folio, 'pdf'));
  });

  document.querySelectorAll('.btn-pay').forEach((b) => {
    b.addEventListener('click', () => {
      const inv = state.invoices.find((x) => x.dbId === Number(b.dataset.pay));
      if (!inv) return;
      const payForm = document.getElementById('paymentForm');
      clearFormErrors(payForm);
      document.getElementById('payInvoiceId').value = inv.dbId;
      document.getElementById('payInvoiceLabel').textContent = `${inv.id} — Saldo pendiente: ${currency(inv.balance)}`;
      document.getElementById('payAmount').value = Number(inv.balance).toFixed(2);
      const modal = document.getElementById('paymentModal');
      modal.classList.remove('hidden');
      modal.classList.add('flex');
    });
  });

  document.querySelectorAll('.btn-cancel').forEach((b) => {
    b.addEventListener('click', async () => {
      const inv = state.invoices.find((x) => x.dbId === Number(b.dataset.cancel));
      if (!inv) return;
      if (!confirm(`¿Seguro que deseas cancelar el comprobante ${inv.id}? Esta acción no se puede deshacer.`)) return;

      const res = await api(`/facturas/${inv.dbId}/cancelar`, { method: 'POST' });
      if (!res) return;

      showToast(`Comprobante ${inv.id} cancelado.`, 'warn');
      renderInvoices();
      renderDashboard();
    });
  });
}

function renderCatalogs() {
  document.getElementById('clientsList').innerHTML = state.clients.map((c) => `
    <div class="py-2.5 flex flex-wrap items-center justify-between gap-2 min-w-0">
      <div class="min-w-0">
        <p class="font-medium text-slate-900 break-words">${escapeHtml(c.name)}</p>
        <p class="text-xs text-slate-500">RFC: ${escapeHtml(c.rfc)} • Régimen ${escapeHtml(c.regimen)} • C.P. ${escapeHtml(c.cp)}</p>
      </div>
      <span class="text-xs text-slate-500 break-all">${escapeHtml(c.email)}</span>
    </div>
  `).join('');

  document.getElementById('productsList').innerHTML = state.products.map((p) => `
    <div class="py-2.5 flex flex-wrap items-center justify-between gap-2 min-w-0">
      <div class="min-w-0">
        <p class="font-medium text-slate-900 break-words">${escapeHtml(p.desc)}</p>
        <p class="text-xs text-slate-500">SAT: ${escapeHtml(p.sat)} • Unidad: ${escapeHtml(p.unit)} • IVA ${p.iva}%</p>
      </div>
      <span class="font-semibold text-slate-800 whitespace-nowrap">${currency(p.price)}</span>
    </div>
  `).join('');
}

async function renderUsers() {
  if (!hasRole(['Administrador'])) return;
  const usuarios = await api('/usuarios');
  if (!usuarios) return;

  state.users = usuarios.map((u) => ({ id: u.id, name: u.nombre, email: u.email, role: u.rol, active: u.activo }));

  document.getElementById('usersTableBody').innerHTML = state.users.map((u) => `
    <tr>
      <td data-label="Nombre" class="py-2.5 px-3 font-medium">${escapeHtml(u.name)}</td>
      <td data-label="Correo" class="py-2.5 px-3 text-xs break-all">${escapeHtml(u.email)}</td>
      <td data-label="Rol" class="py-2.5 px-3 text-xs font-semibold">${escapeHtml(u.role)}</td>
      <td data-label="Estado" class="py-2.5 px-3">
        <span class="px-2 py-0.5 rounded-full text-xs ${u.active ? 'bg-emerald-100 text-emerald-800' : 'bg-slate-200 text-slate-600'}">
          ${u.active ? 'Activo' : 'Suspendido'}
        </span>
      </td>
      <td data-label="Acciones" class="py-2.5 px-3 text-right cell-actions">
        ${u.id !== state.currentUser.id ? `
          <button type="button" data-toggle-user="${u.id}" class="btn-toggle-user px-2.5 py-1 md:p-0 rounded border border-blue-200 bg-blue-50 md:bg-transparent md:border-0 text-xs font-medium text-blue-700 hover:underline">
            ${u.active ? 'Suspender' : 'Activar'}
          </button>
        ` : '<span class="text-xs text-slate-400">Sesión actual</span>'}
      </td>
    </tr>
  `).join('');

  document.querySelectorAll('.btn-toggle-user').forEach((btn) => {
    btn.addEventListener('click', async () => {
      const target = state.users.find((u) => u.id === Number(btn.dataset.toggleUser));
      if (!target) return;
      const res = await api(`/usuarios/${target.id}/estado`, { method: 'POST' });
      if (!res) return;
      renderUsers();
      renderAudit();
      showToast(`Estado actualizado para ${target.name}.`, 'info');
    });
  });
}

async function renderAudit() {
  if (!hasRole(['Administrador'])) return;
  const eventos = await api('/bitacora');
  if (!eventos) return;

  state.audit = eventos.map((e) => ({
    ts: e.fecha.slice(0, 19).replace('T', ' '),
    actor: e.actor || 'Sistema',
    action: e.accion,
    detail: e.detalle || ''
  }));

  document.getElementById('auditTableBody').innerHTML = state.audit.map((a) => `
    <tr>
      <td data-label="Fecha / Hora" class="py-2 px-3 font-mono text-xs text-slate-500 whitespace-nowrap">${escapeHtml(a.ts)}</td>
      <td data-label="Usuario / Rol" class="py-2 px-3 text-xs font-medium">${escapeHtml(a.actor)}</td>
      <td data-label="Acción" class="py-2 px-3"><span class="bg-slate-100 text-slate-800 px-2 py-0.5 rounded text-xs font-mono">${escapeHtml(a.action)}</span></td>
      <td data-label="Detalle" class="py-2 px-3 text-xs text-slate-700 cell-stack">${escapeHtml(a.detail)}</td>
    </tr>
  `).join('');
}

/* ==================== EVENTOS ==================== */

document.getElementById('loginForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  const errEl = document.getElementById('loginError');
  errEl.classList.add('hidden');

  const okEmail = validators.loginEmail();
  const okPass = validators.loginPassword();
  if (!okEmail || !okPass) return;

  const res = await login(
    document.getElementById('loginEmail').value.trim(),
    document.getElementById('loginPassword').value
  );
  if (!res.ok) {
    errEl.textContent = res.message;
    errEl.classList.remove('hidden');
  }
});

document.querySelectorAll('.demo-fill').forEach((btn) => {
  btn.addEventListener('click', () => {
    const loginForm = document.getElementById('loginForm');
    clearFormErrors(loginForm);
    document.getElementById('loginError').classList.add('hidden');
    document.getElementById('loginEmail').value = btn.dataset.demoEmail;
    document.getElementById('loginPassword').value = btn.dataset.demoPass;
  });
});

document.getElementById('invClient').addEventListener('change', (e) => {
  const client = state.clients.find((c) => String(c.id) === String(e.target.value));
  if (client) {
    const emailEl = document.getElementById('invEmail');
    emailEl.value = client.email;
    validators.invEmail();
  }
});

document.getElementById('invMetodoPago').addEventListener('change', (e) => {
  const formaEl = document.getElementById('invFormaPago');
  if (e.target.value === 'PPD') {
    formaEl.value = '99';
  } else if (e.target.value === 'PUE' && formaEl.value === '99') {
    formaEl.value = '03';
  }
  setFieldError(formaEl, '');
});

document.getElementById('invFormaPago').addEventListener('change', () => {
  const metodo = document.getElementById('invMetodoPago').value;
  const formaEl = document.getElementById('invFormaPago');
  if (metodo === 'PPD' && formaEl.value !== '99') {
    setFieldError(formaEl, 'Con PPD la forma de pago debe ser 99 - Por definir.');
  } else if (metodo === 'PUE' && formaEl.value === '99') {
    setFieldError(formaEl, 'Con PUE selecciona una forma de pago distinta a 99.');
  } else {
    setFieldError(formaEl, '');
  }
});

document.getElementById('btnOpenSidebar').addEventListener('click', openSidebar);
document.getElementById('btnCloseSidebar').addEventListener('click', closeSidebar);
document.getElementById('sidebarBackdrop').addEventListener('click', closeSidebar);

document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape') {
    closeSidebar();
    const payModal = document.getElementById('paymentModal');
    if (payModal && !payModal.classList.contains('hidden')) {
      document.getElementById('closePayModal').click();
    }
  }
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
  const lines = state.report.map((i) => [i.id, i.uuid, `"${i.clientName.replace(/"/g, '""')}"`, i.rfc, i.date, i.total, i.balance, i.status].join(','));
  const blob = new Blob(['\uFEFF' + headers.concat(lines).join('\n')], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = 'reporte_facturacion.csv';
  a.click();
  URL.revokeObjectURL(url);
  showToast('Reporte CSV exportado.', 'success');
});

document.getElementById('toStep2').addEventListener('click', () => {
  if (!validateStep1()) return;
  setStep(2);
});
document.getElementById('backToStep1').addEventListener('click', () => setStep(1));
document.getElementById('toStep3').addEventListener('click', () => {
  if (!validateAllConcepts()) return;
  setStep(3);
});
document.getElementById('backToStep2').addEventListener('click', () => setStep(2));

document.getElementById('btnAddConcept').addEventListener('click', () => {
  if (state.products.length === 0) return showToast('No hay productos registrados en el catálogo.', 'warn');
  const usedIds = new Set(state.concepts.map((c) => Number(c.productId)));
  const nextProd =
    state.products.find((p) => !usedIds.has(Number(p.id))) ||
    state.products[state.concepts.length % state.products.length] ||
    state.products[0];
  state.concepts.push(newConcept(nextProd));
  renderConcepts();
});

document.getElementById('invoiceForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  if (!canOperateInvoices()) return showToast('Tu perfil no tiene permisos para emitir facturas.', 'warn');

  if (!validateStep1()) {
    setStep(1);
    return;
  }
  if (!validateAllConcepts()) {
    setStep(2);
    return;
  }

  const client = state.clients.find((c) => String(c.id) === String(document.getElementById('invClient').value));
  if (!client) return showToast('Selecciona un cliente receptor.', 'warn');

  const wantEmail = document.getElementById('chkSendEmail').checked;
  const body = {
    idSerie: Number(document.getElementById('invSerie').value),
    idCliente: client.id,
    usoCfdi: document.getElementById('invUsoCfdi').value,
    formaPago: document.getElementById('invFormaPago').value,
    metodoPago: document.getElementById('invMetodoPago').value,
    correoEnvio: document.getElementById('invEmail').value.trim(),
    enviarCorreo: wantEmail,
    conceptos: state.concepts.map((c) => {
      const catalogProd = state.products.find((p) => Number(p.id) === Number(c.productId));
      return {
        idProducto: catalogProd ? catalogProd.id : Number(c.productId),
        descripcion: catalogProd ? catalogProd.desc : String(c.desc || '').trim(),
        cantidad: Number(c.qty),
        precioUnitario: Number(c.price),
        descuento: Number(c.discount || 0),
        tasaIva: Number(c.ivaRate || 0),
        tasaRetencion: Number(c.retRate || 0)
      };
    })
  };

  const btn = document.getElementById('btnStampInvoice');
  btn.disabled = true;
  const factura = await api('/facturas', { method: 'POST', body: JSON.stringify(body) });
  btn.disabled = false;
  if (!factura) return;

  if (wantEmail) {
    if (factura.correoEnviado) {
      showToast(`Factura ${factura.folio} certificada y enviada a ${body.correoEnvio}.`, 'success');
    } else {
      showToast(`Factura ${factura.folio} certificada. ${factura.mensajeCorreo || 'Descarga XML y PDF en Comprobantes.'}`, 'info');
    }
  } else {
    showToast(`Factura ${factura.folio} certificada correctamente.`, 'success');
  }

  state.concepts = [];
  await loadCatalogs();
  setStep(1);
  switchView('comprobantes');
  renderInvoices();
  renderDashboard();
});

document.getElementById('closePayModal').addEventListener('click', () => {
  const modal = document.getElementById('paymentModal');
  modal.classList.add('hidden');
  modal.classList.remove('flex');
  clearFormErrors(document.getElementById('paymentForm'));
});

document.getElementById('paymentForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  if (!canOperateInvoices()) return showToast('Sin permisos para registrar pagos.', 'warn');
  if (!validators.payAmount()) return;

  const id = Number(document.getElementById('payInvoiceId').value);
  const amount = Number(document.getElementById('payAmount').value.trim());

  const res = await api(`/facturas/${id}/pagos`, {
    method: 'POST',
    body: JSON.stringify({ monto: amount, formaPago: document.getElementById('payMethod').value })
  });
  if (!res) return;

  showToast(`Abono aplicado a ${res.folio}.`, 'success');
  document.getElementById('closePayModal').click();
  renderInvoices();
  renderDashboard();
});

document.getElementById('clientForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  if (!canOperateInvoices()) return showToast('Sin permisos para agregar clientes.', 'warn');

  const valid = [
    validators.cliRfc(),
    validators.cliName(),
    validators.cliRegimen(),
    validators.cliCp(),
    validators.cliEmail()
  ].every(Boolean);
  if (!valid) return;

  const cliente = await api('/clientes', {
    method: 'POST',
    body: JSON.stringify({
      rfc: document.getElementById('cliRfc').value.trim().toUpperCase(),
      razonSocial: document.getElementById('cliName').value.trim(),
      regimenFiscal: document.getElementById('cliRegimen').value.trim(),
      codigoPostal: document.getElementById('cliCp').value.trim(),
      email: document.getElementById('cliEmail').value.trim().toLowerCase()
    })
  });
  if (!cliente) return;

  e.target.reset();
  clearFormErrors(e.target);
  loadCatalogs();
  showToast('Cliente fiscal registrado correctamente.', 'success');
});

document.getElementById('productForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  if (!canOperateInvoices()) return showToast('Sin permisos para agregar productos.', 'warn');

  const valid = [
    validators.prodSat(),
    validators.prodUnit(),
    validators.prodDesc(),
    validators.prodPrice(),
    validators.prodIva()
  ].every(Boolean);
  if (!valid) return;

  const producto = await api('/productos', {
    method: 'POST',
    body: JSON.stringify({
      claveSat: document.getElementById('prodSat').value.trim(),
      claveUnidad: document.getElementById('prodUnit').value.trim().toUpperCase(),
      descripcion: document.getElementById('prodDesc').value.trim(),
      precioUnitario: Number(document.getElementById('prodPrice').value.trim()),
      tasaIva: Number(document.getElementById('prodIva').value.trim())
    })
  });
  if (!producto) return;

  e.target.reset();
  document.getElementById('prodIva').value = '16';
  clearFormErrors(e.target);
  loadCatalogs();
  showToast('Producto o servicio guardado correctamente.', 'success');
});

document.getElementById('userForm').addEventListener('submit', async (e) => {
  e.preventDefault();
  if (!hasRole(['Administrador'])) return showToast('Solo el Administrador puede crear usuarios.', 'warn');

  const valid = [
    validators.usrName(),
    validators.usrEmail(),
    validators.usrPass()
  ].every(Boolean);
  if (!valid) return;

  const usuario = await api('/usuarios', {
    method: 'POST',
    body: JSON.stringify({
      nombre: document.getElementById('usrName').value.trim(),
      email: document.getElementById('usrEmail').value.trim().toLowerCase(),
      rol: document.getElementById('usrRole').value,
      password: document.getElementById('usrPass').value
    })
  });
  if (!usuario) return;

  e.target.reset();
  clearFormErrors(e.target);
  renderUsers();
  renderAudit();
  showToast(`Usuario ${usuario.nombre} creado correctamente.`, 'success');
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
