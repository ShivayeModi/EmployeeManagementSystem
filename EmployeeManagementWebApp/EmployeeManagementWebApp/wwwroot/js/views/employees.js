import { api } from '../api.js';
import {
    confirmDialog, debounce, el, emptyState, field, formatDate, formDialog, options, pageHeader, table, toast, todayIso,
} from '../ui.js';

export async function employeesView() {
    const [departments, roles] = await Promise.all([api.departments.list(), api.roles.list()]);
    const filters = { search: '', departmentId: '', roleId: '' };

    const results = el('div', { class: 'card' });
    const count = el('span', { class: 'muted' });

    async function refresh() {
        try {
            const employees = await api.employees.list(filters);
            const filtered = filters.search || filters.departmentId || filters.roleId;
            count.textContent = `${employees.length} ${employees.length === 1 ? 'employee' : 'employees'}${filtered ? ' match' : ''}`;
            results.replaceChildren(renderList(employees, filtered));
        } catch (e) {
            toast(e.message, 'error');
        }
    }

    function renderList(employees, filtered) {
        if (employees.length === 0) {
            if (filtered) return emptyState('No matching employees', 'Try a different search or clear the filters.');
            if (!departments.length || !roles.length) {
                return emptyState('Set up departments and roles first',
                    el('span', {}, 'Every employee belongs to a department and has a role. Add some under ',
                        el('a', { href: '#/departments' }, 'Departments'), ' and ', el('a', { href: '#/roles' }, 'Roles'), '.'));
            }
            return emptyState('No employees yet', 'Use “Add employee” to create the first record.');
        }
        return table([
            {
                label: 'Name',
                render: (e) => el('span', {}, el('strong', {}, `${e.firstName} ${e.lastName}`), el('span', { class: 'sub' }, e.email)),
            },
            { label: 'Phone', render: (e) => e.phone || '—', class: 'nowrap' },
            { label: 'Department', render: (e) => e.departmentName },
            { label: 'Role', render: (e) => e.roleName },
            { label: 'Hired', render: (e) => formatDate(e.hireDate), class: 'nowrap' },
            {
                label: 'Actions',
                class: 'actions',
                render: (e) => [
                    el('button', { type: 'button', class: 'btn-link', onClick: () => openForm(e), 'aria-label': `Edit ${e.firstName} ${e.lastName}` }, 'Edit'),
                    el('button', { type: 'button', class: 'btn-link danger', onClick: () => remove(e), 'aria-label': `Delete ${e.firstName} ${e.lastName}` }, 'Delete'),
                ],
            },
        ], employees);
    }

    function openForm(employee) {
        if (!departments.length || !roles.length) {
            toast('Create at least one department and one role first.', 'error');
            return;
        }
        const e = employee ?? {};
        formDialog({
            title: employee ? 'Edit employee' : 'Add employee',
            submitLabel: employee ? 'Save changes' : 'Add employee',
            fields: [
                field('First name', el('input', { name: 'firstName', required: true, maxlength: 100, value: e.firstName, autocomplete: 'off' })),
                field('Last name', el('input', { name: 'lastName', required: true, maxlength: 100, value: e.lastName, autocomplete: 'off' })),
                field('Email', el('input', { name: 'email', type: 'email', required: true, maxlength: 256, value: e.email, autocomplete: 'off' }), { span2: true }),
                field('Phone', el('input', { name: 'phone', type: 'tel', maxlength: 30, value: e.phone, placeholder: 'Optional' })),
                field('Hire date', el('input', { name: 'hireDate', type: 'date', required: true, value: e.hireDate ?? todayIso() })),
                field('Department', el('select', { name: 'departmentId', required: true }, options(departments, e.departmentId, 'Select a department'))),
                field('Role', el('select', { name: 'roleId', required: true }, options(roles, e.roleId, 'Select a role'))),
            ],
            onSubmit: async (values) => {
                const body = {
                    ...values,
                    phone: values.phone || null,
                    departmentId: Number(values.departmentId),
                    roleId: Number(values.roleId),
                };
                if (employee) {
                    await api.employees.update(employee.id, body);
                    toast(`Saved ${body.firstName} ${body.lastName}.`);
                } else {
                    await api.employees.create(body);
                    toast(`Added ${body.firstName} ${body.lastName}.`);
                }
                await refresh();
            },
        });
    }

    async function remove(employee) {
        const name = `${employee.firstName} ${employee.lastName}`;
        const ok = await confirmDialog({
            title: 'Delete employee?',
            message: `${name} will be removed permanently. The deletion is kept in the audit log.`,
            confirmLabel: 'Delete',
            danger: true,
        });
        if (!ok) return;
        try {
            await api.employees.remove(employee.id);
            toast(`Deleted ${name}.`);
            await refresh();
        } catch (e) {
            toast(e.message, 'error');
        }
    }

    const search = el('input', {
        type: 'search',
        class: 'search',
        placeholder: 'Search by name, email or phone',
        'aria-label': 'Search employees',
        onInput: debounce((event) => { filters.search = event.target.value.trim(); refresh(); }),
    });
    const departmentFilter = el('select', {
        'aria-label': 'Filter by department',
        onChange: (event) => { filters.departmentId = event.target.value; refresh(); },
    }, options(departments, '', 'All departments'));
    const roleFilter = el('select', {
        'aria-label': 'Filter by role',
        onChange: (event) => { filters.roleId = event.target.value; refresh(); },
    }, options(roles, '', 'All roles'));

    await refresh();

    return el('section', {},
        pageHeader('Employees', count,
            el('button', { type: 'button', class: 'btn btn-primary', onClick: () => openForm(null) }, 'Add employee')),
        el('div', { class: 'toolbar' }, search, departmentFilter, roleFilter),
        results);
}
