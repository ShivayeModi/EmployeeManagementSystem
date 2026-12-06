import { api, session } from './api.js';
import { clear, closeModal, initials, loading, toast } from './ui.js';
import { employeesView } from './views/employees.js';
import { departmentsView, rolesView } from './views/lookups.js';
import { usersView } from './views/users.js';
import { auditView } from './views/audit.js';

const routes = {
    employees: { title: 'Employees', render: employeesView },
    departments: { title: 'Departments', render: departmentsView },
    roles: { title: 'Roles', render: rolesView },
    users: { title: 'Users', render: usersView },
    audit: { title: 'Audit log', render: auditView },
};

const $ = (id) => document.getElementById(id);

// ---------- Sign in / out ----------
function showLogin(message) {
    closeModal();
    $('app-view').hidden = true;
    $('login-view').hidden = false;
    const error = $('login-error');
    error.hidden = !message;
    error.textContent = message ?? '';
    $('login-form').elements.email.focus();
    document.title = 'Sign in · Employee Management System';
}

function showApp() {
    const { user } = session.get();
    $('login-view').hidden = true;
    $('app-view').hidden = false;
    $('user-name').textContent = user.name;
    $('user-email').textContent = user.email;
    $('user-avatar').textContent = initials(user.name);
    route();
}

$('login-form').addEventListener('submit', async (event) => {
    event.preventDefault();
    const form = event.target;
    const button = form.querySelector('button[type=submit]');
    const error = $('login-error');
    const email = form.elements.email.value.trim();
    const password = form.elements.password.value;

    if (!email || !password) {
        error.textContent = 'Enter your email and password.';
        error.hidden = false;
        return;
    }

    button.disabled = true;
    button.textContent = 'Signing in…';
    try {
        session.set(await api.login(email, password));
        form.reset();
        showApp();
    } catch (e) {
        error.textContent = e.status === 401 ? 'Incorrect email or password.' : e.message;
        error.hidden = false;
    } finally {
        button.disabled = false;
        button.textContent = 'Sign in';
    }
});

$('logout-button').addEventListener('click', () => {
    session.clear();
    location.hash = '';
    showLogin();
});

session.onUnauthorized(() => showLogin('Your session has expired. Please sign in again.'));

// ---------- Routing ----------
let renderToken = 0;

async function route() {
    if (!session.get()) {
        showLogin();
        return;
    }

    const name = location.hash.replace(/^#\/?/, '').split('?')[0] || 'employees';
    const current = routes[name] ?? routes.employees;
    if (!routes[name]) {
        history.replaceState(null, '', '#/employees');
    }

    for (const link of document.querySelectorAll('.sidebar nav a')) {
        link.toggleAttribute('aria-current', link.dataset.route === (routes[name] ? name : 'employees'));
        if (link.hasAttribute('aria-current')) link.setAttribute('aria-current', 'page');
    }
    document.title = `${current.title} · Employee Management System`;

    const content = $('content');
    const token = ++renderToken;
    clear(content).append(loading());
    try {
        const view = await current.render();
        if (token === renderToken) clear(content).append(view); // ignore stale renders after fast navigation
    } catch (e) {
        if (e.status === 401) return; // already handled by the session hook
        if (token === renderToken) clear(content);
        toast(e.message, 'error');
    }
    content.focus({ preventScroll: true });
}

window.addEventListener('hashchange', route);

// ---------- Boot ----------
if (!window.APP_CONFIG?.apiBaseUrl) {
    document.body.textContent = 'Configuration error: ApiBaseUrl is not set for the web app.';
} else if (session.get()) {
    showApp();
} else {
    showLogin();
}
