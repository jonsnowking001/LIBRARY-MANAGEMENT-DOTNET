/**
 * Library Management System — Interactive Behaviors
 */

function initPageBehaviors() {
    // 1. Return Book quick-fill rows
    const returnStudentInput = document.getElementById('StudentCode');
    const returnBookInput = document.getElementById('BookCode');

    if (returnStudentInput && returnBookInput) {
        document.querySelectorAll('[data-return-student][data-return-book]').forEach(row => {
            row.addEventListener('click', () => {
                returnStudentInput.value = row.getAttribute('data-return-student') || '';
                returnBookInput.value = row.getAttribute('data-return-book') || '';
                returnStudentInput.focus();
            });
        });
    }

    // 2. Apple Delete Confirmation Modal
    const deleteModalEl = document.getElementById('deleteConfirmModal');
    if (deleteModalEl && typeof bootstrap !== 'undefined') {
        const deleteModal = new bootstrap.Modal(deleteModalEl);
        const deleteTitleEl = document.getElementById('deleteConfirmTitle');
        const deleteFormEl = document.getElementById('deleteConfirmForm');

        document.querySelectorAll('[data-delete-url]').forEach(btn => {
            btn.addEventListener('click', (e) => {
                e.preventDefault();
                const url = btn.getAttribute('data-delete-url');
                const title = btn.getAttribute('data-delete-title') || 'this item';
                if (deleteFormEl && url) {
                    deleteFormEl.setAttribute('action', url);
                }
                if (deleteTitleEl) {
                    deleteTitleEl.textContent = title;
                }
                deleteModal.show();
            });
        });
    }

    // 3. Reports segmented tabs
    const tabButtons = document.querySelectorAll('[data-report-tab]');
    const tabPanels = document.querySelectorAll('[data-report-panel]');
    if (tabButtons.length > 0 && tabPanels.length > 0) {
        tabButtons.forEach(btn => {
            btn.addEventListener('click', () => {
                const target = btn.getAttribute('data-report-tab');
                tabButtons.forEach(b => b.classList.remove('active'));
                btn.classList.add('active');
                tabPanels.forEach(panel => {
                    panel.style.display = panel.getAttribute('data-report-panel') === target ? 'block' : 'none';
                });
            });
        });
    }
}

function showNavProgress() {
    let bar = document.getElementById('page-progress-bar');
    if (!bar) {
        bar = document.createElement('div');
        bar.id = 'page-progress-bar';
        document.body.prepend(bar);
    }
    bar.classList.add('active');
    bar.style.width = '65%';
}

function resetNavProgress() {
    const bar = document.getElementById('page-progress-bar');
    if (bar) {
        bar.classList.remove('active');
        bar.style.width = '0%';
    }
}

document.addEventListener('DOMContentLoaded', () => {
    initPageBehaviors();

    // Lightweight visual feedback on native link navigation (never blocks or intercepts)
    document.addEventListener('click', (e) => {
        if (e.defaultPrevented) return;
        const link = e.target.closest('a');
        if (!link || !link.href) return;
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || e.button !== 0) return;
        if (link.hasAttribute('download') || link.getAttribute('target') === '_blank') return;

        const rawHref = link.getAttribute('href') || '';
        if (rawHref.startsWith('#') || rawHref.startsWith('javascript:')) return;

        const url = new URL(link.href, window.location.origin);
        if (url.origin !== window.location.origin) return;
        if (url.pathname === window.location.pathname && url.search === window.location.search && url.hash) return;

        showNavProgress();
    });
});

// Ensure progress bar is always cleared when returning via browser Back/Forward cache
window.addEventListener('pageshow', resetNavProgress);
