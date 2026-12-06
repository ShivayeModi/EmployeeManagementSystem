// Thin client for the Employees API: attaches the bearer token and turns
// ProblemDetails responses into ApiError instances the UI can display.

const TOKEN_KEY = 'ems.session';
const baseUrl = (window.APP_CONFIG?.apiBaseUrl ?? '').replace(/\/$/, '');

export class ApiError extends Error {
    constructor(status, message, fieldErrors = {}) {
        super(message);
        this.status = status;
        this.fieldErrors = fieldErrors; // { fieldName: "message" }, keys camelCased
    }
}

// ---------- Session ----------
let onUnauthorized = () => {};

export const session = {
    get() {
        try {
            const s = JSON.parse(localStorage.getItem(TOKEN_KEY));
            if (s && new Date(s.expiresAt) > new Date()) return s;
        } catch { /* corrupt entry: treat as signed out */ }
        localStorage.removeItem(TOKEN_KEY);
        return null;
    },
    set(login) {
        localStorage.setItem(TOKEN_KEY, JSON.stringify(login));
    },
    clear() {
        localStorage.removeItem(TOKEN_KEY);
    },
    onUnauthorized(handler) {
        onUnauthorized = handler;
    },
};

// ---------- Core request ----------
function camel(key) {
    // "FirstName" -> "firstName", "$.hireDate" -> "hireDate"
    const k = key.replace(/^\$\./, '');
    return k.charAt(0).toLowerCase() + k.slice(1);
}

async function request(method, path, body) {
    const headers = { Accept: 'application/json' };
    const s = session.get();
    if (s) headers.Authorization = `Bearer ${s.token}`;
    if (body !== undefined) headers['Content-Type'] = 'application/json';

    let response;
    try {
        response = await fetch(`${baseUrl}/api${path}`, {
            method,
            headers,
            body: body === undefined ? undefined : JSON.stringify(body),
        });
    } catch {
        throw new ApiError(0, 'Cannot reach the server. Check your connection and try again.');
    }

    if (response.status === 401 && s) {
        session.clear();
        onUnauthorized();
        throw new ApiError(401, 'Your session has expired. Please sign in again.');
    }

    if (response.status === 204) return null;

    const isJson = response.headers.get('content-type')?.includes('json');
    const data = isJson ? await response.json() : null;

    if (!response.ok) {
        const fieldErrors = {};
        for (const [key, messages] of Object.entries(data?.errors ?? {})) {
            fieldErrors[camel(key)] = Array.isArray(messages) ? messages[0] : String(messages);
        }
        let message = data?.title || data?.detail || `Request failed (${response.status}).`;
        if (response.status === 429) message = 'Too many attempts. Wait a minute and try again.';
        if (response.status === 403) message = 'You do not have permission to do that.';
        throw new ApiError(response.status, message, fieldErrors);
    }
    return data;
}

const get = (path) => request('GET', path);
const post = (path, body) => request('POST', path, body);
const put = (path, body) => request('PUT', path, body);
const del = (path) => request('DELETE', path);

function query(params) {
    const q = new URLSearchParams();
    for (const [k, v] of Object.entries(params)) {
        if (v !== undefined && v !== null && v !== '') q.set(k, v);
    }
    const s = q.toString();
    return s ? `?${s}` : '';
}

// ---------- Endpoints ----------
export const api = {
    login: (email, password) => post('/auth/login', { email, password }),
    me: () => get('/auth/me'),

    employees: {
        list: (filters = {}) => get(`/employees${query(filters)}`),
        create: (e) => post('/employees', e),
        update: (id, e) => put(`/employees/${id}`, e),
        remove: (id) => del(`/employees/${id}`),
    },
    departments: lookup('/departments'),
    roles: lookup('/roles'),
    users: {
        list: () => get('/users'),
        create: (u) => post('/users', u),
        update: (id, u) => put(`/users/${id}`, u),
        remove: (id) => del(`/users/${id}`),
    },
    auditLogs: {
        list: (filters = {}) => get(`/auditlogs${query(filters)}`),
    },
};

function lookup(path) {
    return {
        list: () => get(path),
        create: (name) => post(path, { name }),
        update: (id, name) => put(`${path}/${id}`, { name }),
        remove: (id) => del(`${path}/${id}`),
    };
}
