document.addEventListener('DOMContentLoaded', () => {
    // Wire up Return Book quick-fill rows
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

    // Wire up Apple Delete Confirmation Modal
    const deleteModalEl = document.getElementById('deleteConfirmModal');
    if (deleteModalEl && typeof bootstrap !== 'undefined') {
        const deleteModal = new bootstrap.Modal(deleteModalEl);
        const deleteTitleEl = document.getElementById('deleteConfirmTitle');
        const deleteFormEl = document.getElementById('deleteConfirmForm');

        document.querySelectorAll('[data-delete-url]').forEach(btn => {
            btn.addEventListener('click', () => {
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

    // Wire up Reports segmented tabs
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
});
