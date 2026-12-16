// Buttons with data-print open the print dialog; data-confirm asks before submitting.
var sidebarStorageKey = 'dwcc-sidebar-collapsed';
var savedSidebarCollapsed = localStorage.getItem(sidebarStorageKey) === 'true';
document.querySelectorAll('.admin-layout').forEach(function (layout) {
    updateSidebarToggle(layout, savedSidebarCollapsed);
});

document.addEventListener('click', function (e) {
    if (e.target.closest('[data-print]')) window.print();
});
document.addEventListener('submit', function (e) {
    var message = e.target.getAttribute('data-confirm');
    if (message && !window.confirm(message)) e.preventDefault();
});

document.addEventListener('input', function (e) {
    var countedField = e.target.closest('[data-character-count]');
    if (!countedField) return;

    var output = countedField.closest('.request-field').querySelector('[data-character-count-value]');
    if (output) output.textContent = String(countedField.value.length);
});

document.addEventListener('input', function (e) {
    var filter = e.target.closest('[data-location-filter]');
    if (!filter) return;

    var page = filter.closest('.location-manage-card');
    var rows = page.querySelectorAll('[data-location-row]');
    var visibleCount = 0;
    var term = filter.value.trim().toLowerCase();
    rows.forEach(function (row) {
        var matches = row.getAttribute('data-location-name').includes(term);
        row.hidden = !matches;
        if (matches) visibleCount++;
    });

    var count = page.querySelector('[data-location-count]');
    if (count) count.textContent = 'Showing ' + visibleCount + ' of ' + rows.length + ' locations';
});

document.addEventListener('input', function (e) {
    var filter = e.target.closest('[data-category-filter]');
    if (!filter) return;

    var page = filter.closest('.category-manage-card');
    var rows = page.querySelectorAll('[data-category-row]');
    var visibleCount = 0;
    var term = filter.value.trim().toLowerCase();
    rows.forEach(function (row) {
        var matches = row.getAttribute('data-category-name').includes(term);
        row.hidden = !matches;
        if (matches) visibleCount++;
    });

    var count = page.querySelector('[data-category-count]');
    if (count) count.textContent = 'Showing ' + visibleCount + ' of ' + rows.length + ' categories';
});

document.addEventListener('click', function (e) {
    var toggle = e.target.closest('[data-password-toggle]');
    if (!toggle) return;

    var input = document.getElementById(toggle.getAttribute('aria-controls'));
    if (!input) return;

    var showPassword = input.type === 'password';
    input.type = showPassword ? 'text' : 'password';
    var eye = toggle.querySelector('svg');
    var slash = eye.querySelector('[data-eye-slash]');
    if (showPassword && !slash) {
        slash = document.createElementNS('http://www.w3.org/2000/svg', 'path');
        slash.setAttribute('d', 'M3 3l18 18');
        slash.setAttribute('data-eye-slash', '');
        eye.appendChild(slash);
    } else if (!showPassword && slash) {
        slash.remove();
    }

    toggle.setAttribute('aria-label', (showPassword ? 'Hide ' : 'Show ')
        + toggle.getAttribute('aria-label').replace(/^(Show|Hide) /, '').toLowerCase());
    toggle.setAttribute('aria-pressed', String(showPassword));
});

document.addEventListener('input', function (e) {
    var form = e.target.closest('[data-account-password-form]');
    if (!form) return;

    var currentPasswordField = form.querySelector('#CurrentPassword');
    var currentPassword = currentPasswordField ? currentPasswordField.value : '';
    var newPassword = form.querySelector('#NewPassword').value;
    var checks = {
        length: newPassword.length >= 8,
        complexity: /[A-Z]/.test(newPassword) && /\d/.test(newPassword),
        different: !currentPasswordField || (newPassword.length > 0 && newPassword !== currentPassword)
    };

    form.querySelectorAll('[data-password-rule]').forEach(function (rule) {
        rule.classList.toggle('is-met', checks[rule.getAttribute('data-password-rule')]);
    });
});

document.addEventListener('change', function (e) {
    var activeInput = e.target.closest('.location-table-checkbox input');
    if (activeInput) {
        updateLocationStatus(activeInput.closest('[data-location-row]'), activeInput.checked);
        return;
    }

    var categoryInput = e.target.closest('.category-table-checkbox input');
    if (categoryInput)
        updateCategoryStatus(categoryInput.closest('[data-category-row]'), categoryInput.checked);
});

document.addEventListener('click', function (e) {
    var categoryEdit = e.target.closest('[data-category-edit]');
    if (categoryEdit) {
        var editRow = categoryEdit.closest('[data-category-row]');
        var editForm = editRow.querySelector('form');
        editRow.querySelector('.category-name-input').readOnly = false;
        editRow.querySelector('.category-table-checkbox input').disabled = false;
        categoryEdit.hidden = true;
        editForm.querySelector('[data-category-save]').disabled = false;
        editForm.querySelector('[data-category-cancel]').hidden = false;
        editRow.querySelector('.category-name-input').focus({ preventScroll: true });
        return;
    }

    var categoryCancel = e.target.closest('[data-category-cancel]');
    if (categoryCancel) {
        var cancelRow = categoryCancel.closest('[data-category-row]');
        var cancelForm = cancelRow.querySelector('form');
        var categoryName = cancelRow.querySelector('.category-name-input');
        var categoryActive = cancelRow.querySelector('.category-table-checkbox input');
        categoryName.value = categoryName.defaultValue;
        categoryActive.checked = categoryActive.defaultChecked;
        categoryName.readOnly = true;
        categoryActive.disabled = true;
        updateCategoryStatus(cancelRow, categoryActive.checked);
        cancelForm.querySelector('[data-category-edit]').hidden = false;
        cancelForm.querySelector('[data-category-save]').disabled = true;
        categoryCancel.hidden = true;
        return;
    }

    var locationEdit = e.target.closest('[data-location-edit]');
    if (locationEdit) {
        var editRow = locationEdit.closest('[data-location-row]');
        var editForm = editRow.querySelector('form');
        editRow.querySelector('.location-name-input').readOnly = false;
        editRow.querySelector('.location-table-checkbox input').disabled = false;
        locationEdit.hidden = true;
        editForm.querySelector('[data-location-save]').disabled = false;
        editForm.querySelector('[data-location-cancel]').hidden = false;
        editRow.querySelector('.location-name-input').focus();
        return;
    }

    var locationCancel = e.target.closest('[data-location-cancel]');
    if (locationCancel) {
        var cancelRow = locationCancel.closest('[data-location-row]');
        var cancelForm = cancelRow.querySelector('form');
        var nameInput = cancelRow.querySelector('.location-name-input');
        var activeInput = cancelRow.querySelector('.location-table-checkbox input');
        nameInput.value = nameInput.defaultValue;
        activeInput.checked = activeInput.defaultChecked;
        nameInput.readOnly = true;
        activeInput.disabled = true;
        updateLocationStatus(cancelRow, activeInput.checked);
        cancelForm.querySelector('[data-location-edit]').hidden = false;
        cancelForm.querySelector('[data-location-save]').disabled = true;
        locationCancel.hidden = true;
        return;
    }

    var sidebarToggle = e.target.closest('[data-sidebar-toggle]');
    if (sidebarToggle) {
        var sidebarLayout = sidebarToggle.closest('.admin-layout');
        var collapsed = !sidebarLayout.classList.contains('sidebar-collapsed');
        localStorage.setItem(sidebarStorageKey, String(collapsed));
        updateSidebarToggle(sidebarLayout, collapsed);
        return;
    }

    var filter = e.target.closest('[data-notification-filter]');
    if (filter) {
        var page = filter.closest('.notifications-page');
        var list = page.querySelector('[data-notifications-list]');
        var selectedFilter = filter.getAttribute('data-notification-filter');
        var visibleCount = 0;

        page.querySelectorAll('[data-notification-filter]').forEach(function (button) {
            var isActive = button === filter;
            button.classList.toggle('is-active', isActive);
            button.setAttribute('aria-pressed', String(isActive));
        });

        list.querySelectorAll('[data-notification-state]').forEach(function (item) {
            var isVisible = selectedFilter === 'all'
                || item.getAttribute('data-notification-state') === selectedFilter;
            item.hidden = !isVisible;
            if (isVisible) visibleCount++;
        });

        var emptyState = list.querySelector('[data-notification-filter-empty]');
        if (emptyState) {
            emptyState.hidden = visibleCount > 0;
            emptyState.textContent = selectedFilter === 'unread'
                ? 'You have no unread notifications.'
                : 'You have no read notifications.';
        }
        return;
    }

    var trigger = e.target.closest('[data-notification-trigger]');
    if (trigger) {
        var menu = trigger.closest('[data-notification-menu]');
        var panel = menu.querySelector('.notification-popover');
        var open = panel.hidden;
        closeNotificationMenus();
        panel.hidden = !open;
        trigger.setAttribute('aria-expanded', String(open));
        return;
    }

    if (!e.target.closest('[data-notification-menu]')) closeNotificationMenus();
});

document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape') closeNotificationMenus();
});

function closeNotificationMenus() {
    document.querySelectorAll('[data-notification-menu]').forEach(function (menu) {
        var trigger = menu.querySelector('[data-notification-trigger]');
        var panel = menu.querySelector('.notification-popover');
        if (trigger && panel) {
            panel.hidden = true;
            trigger.setAttribute('aria-expanded', 'false');
        }
    });
}

function updateLocationStatus(row, isActive) {
    var checkboxLabel = row.querySelector('.location-table-checkbox span');
    var status = isActive ? 'Active' : 'Inactive';
    checkboxLabel.textContent = status;
    var badge = row.querySelector('.location-status');
    badge.querySelector('span').textContent = status;
    badge.classList.toggle('is-active', isActive);
    badge.classList.toggle('is-inactive', !isActive);
}

function updateCategoryStatus(row, isActive) {
    var checkboxLabel = row.querySelector('.category-table-checkbox span');
    var status = isActive ? 'Active' : 'Inactive';
    checkboxLabel.textContent = status;
    var badge = row.querySelector('.category-status');
    badge.querySelector('span').textContent = status;
    badge.classList.toggle('is-active', isActive);
    badge.classList.toggle('is-inactive', !isActive);
}

function updateSidebarToggle(layout, collapsed) {
    layout.classList.toggle('sidebar-collapsed', collapsed);
    var toggle = layout.querySelector('[data-sidebar-toggle]');
    if (toggle) {
        toggle.setAttribute('aria-expanded', String(!collapsed));
        toggle.setAttribute('aria-label', collapsed ? 'Expand sidebar' : 'Collapse sidebar');
    }
}
