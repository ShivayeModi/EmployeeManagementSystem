import { api } from '../api.js';
import { confirmDialog, el, emptyState, field, formatDateTime, formDialog, pageHeader, showErrors, table, toast } from '../ui.js';

// Departments and roles behave identically, so one view serves both.
export const departmentsView = () => lookupView({
    title: 'Departments',
    singular: 'department',
    description: 'Groups that employees belong to.',
    placeholder: 'e.g. Sales',
    client: api.departments,
});

export const rolesView = () => lookupView({
    title: 'Roles',
    singular: 'role',
    description: 'Job titles assigned to employees.',
    placeholder: 'e.g. Regional Manager',
    client: api.roles,
});

async function lookupView({ title, singular, description, placeholder, client }) {
    const results = el('div', { class: 'card' });

    async function refresh() {
        const items = await client.list();
        results.replaceChildren(items.length === 0
            ? emptyState(`No ${title.toLowerCase()} yet`, `Add the first ${singular} above.`)
            : table([
                { label: 'Name', render: (i) => el('strong', {}, i.name) },
                { label: 'Employees', render: (i) => String(i.employeeCount) },
                { label: 'Last updated', render: (i) => formatDateTime(i.updatedAt), class: 'nowrap' },
                {
                    label: 'Actions',
                    class: 'actions',
                    render: (i) => [
                        el('button', { type: 'button', class: 'btn-link', onClick: () => rename(i), 'aria-label': `Rename ${i.name}` }, 'Rename'),
                        el('button', {
                            type: 'button',
                            class: 'btn-link danger',
                            onClick: () => remove(i),
                            disabled: i.employeeCount > 0,
                            title: i.employeeCount > 0 ? `Reassign its ${i.employeeCount} employee(s) before deleting` : undefined,
                            'aria-label': `Delete ${i.name}`,
                        }, 'Delete'),
                    ],
                },
            ], items));
    }

    // Quick-add form at the top of the page.
    const nameInput = el('input', { name: 'name', required: true, maxlength: 100, placeholder, 'aria-label': `New ${singular} name` });
    const addError = el('div', { class: 'form-error', role: 'alert', hidden: true });
    const addForm = el('form', { class: 'inline-form', novalidate: true },
        nameInput,
        el('button', { type: 'submit', class: 'btn btn-primary' }, `Add ${singular}`));
    addForm.addEventListener('submit', async (event) => {
        event.preventDefault();
        addError.hidden = true;
        const name = nameInput.value.trim();
        if (!name) {
            nameInput.focus();
            return;
        }
        try {
            await client.create(name);
            toast(`Added ${singular} “${name}”.`);
            nameInput.value = '';
            await refresh();
        } catch (e) {
            showErrors(addForm, addError, e);
        }
    });

    function rename(item) {
        formDialog({
            title: `Rename ${singular}`,
            wide: false,
            fields: [field('Name', el('input', { name: 'name', required: true, maxlength: 100, value: item.name }))],
            onSubmit: async ({ name }) => {
                await client.update(item.id, name);
                toast(`Renamed to “${name}”.`);
                await refresh();
            },
        });
    }

    async function remove(item) {
        const ok = await confirmDialog({
            title: `Delete ${singular}?`,
            message: `“${item.name}” will be removed permanently.`,
            confirmLabel: 'Delete',
            danger: true,
        });
        if (!ok) return;
        try {
            await client.remove(item.id);
            toast(`Deleted “${item.name}”.`);
            await refresh();
        } catch (e) {
            toast(e.message, 'error');
        }
    }

    await refresh();
    return el('section', {}, pageHeader(title, description), addError, addForm, results);
}
