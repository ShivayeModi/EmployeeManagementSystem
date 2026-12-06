import { api, session } from '../api.js';
import { confirmDialog, el, field, formatDateTime, formDialog, initials, pageHeader, table, toast } from '../ui.js';

export async function usersView() {
    const results = el('div', { class: 'card' });
    const me = session.get()?.user;

    async function refresh() {
        const users = await api.users.list();
        results.replaceChildren(table([
            {
                label: 'User',
                render: (u) => el('span', { class: 'user-chip' },
                    el('span', { class: 'avatar', 'aria-hidden': 'true' }, initials(u.name)),
                    el('span', { class: 'user-meta' },
                        el('strong', {}, u.name, u.id === me?.id ? ' (you)' : ''),
                        el('small', {}, u.email))),
            },
            { label: 'Created', render: (u) => formatDateTime(u.createdAt), class: 'nowrap' },
            {
                label: 'Actions',
                class: 'actions',
                render: (u) => [
                    el('button', { type: 'button', class: 'btn-link', onClick: () => openForm(u), 'aria-label': `Edit ${u.name}` }, 'Edit'),
                    el('button', {
                        type: 'button',
                        class: 'btn-link danger',
                        onClick: () => remove(u),
                        disabled: u.id === me?.id,
                        title: u.id === me?.id ? 'You cannot delete your own account' : undefined,
                        'aria-label': `Delete ${u.name}`,
                    }, 'Delete'),
                ],
            },
        ], users));
    }

    function openForm(user) {
        const u = user ?? {};
        formDialog({
            title: user ? 'Edit user' : 'Add user',
            submitLabel: user ? 'Save changes' : 'Add user',
            wide: false,
            fields: [
                field('Name', el('input', { name: 'name', required: true, maxlength: 100, value: u.name, autocomplete: 'off' })),
                field('Email', el('input', { name: 'email', type: 'email', required: true, maxlength: 256, value: u.email, autocomplete: 'off' })),
                field(user ? 'New password' : 'Password',
                    el('input', { name: 'password', type: 'password', required: !user, minlength: 8, maxlength: 128, autocomplete: 'new-password' }),
                    { hint: user ? 'Leave blank to keep the current password.' : 'At least 8 characters.' }),
            ],
            onSubmit: async (values) => {
                const body = { ...values, password: values.password || null };
                if (user) {
                    const updated = await api.users.update(user.id, body);
                    if (user.id === me?.id) {
                        // Keep the sidebar in sync when editing your own profile.
                        session.set({ ...session.get(), user: updated });
                        document.getElementById('user-name').textContent = updated.name;
                        document.getElementById('user-email').textContent = updated.email;
                        document.getElementById('user-avatar').textContent = initials(updated.name);
                    }
                    toast(`Saved ${updated.name}.`);
                } else {
                    await api.users.create(body);
                    toast(`Added ${body.name}. They can now sign in.`);
                }
                await refresh();
            },
        });
    }

    async function remove(user) {
        const ok = await confirmDialog({
            title: 'Delete user?',
            message: `${user.name} will no longer be able to sign in. Any session they have open ends immediately.`,
            confirmLabel: 'Delete',
            danger: true,
        });
        if (!ok) return;
        try {
            await api.users.remove(user.id);
            toast(`Deleted ${user.name}.`);
            await refresh();
        } catch (e) {
            toast(e.message, 'error');
        }
    }

    await refresh();
    return el('section', {},
        pageHeader('Users', 'People who can sign in to this system.',
            el('button', { type: 'button', class: 'btn btn-primary', onClick: () => openForm(null) }, 'Add user')),
        results);
}
