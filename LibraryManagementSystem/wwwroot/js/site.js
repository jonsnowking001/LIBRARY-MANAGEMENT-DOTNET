/**
 * Library Management System — Interactive Behaviors & Accelerated Navigation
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

    // 4. Re-parse client-side validation for dynamically inserted forms
    if (window.jQuery && $.validator && $.validator.unobtrusive) {
        const contentArea = document.querySelector('.content-area');
        if (contentArea) {
            $(contentArea).find('form').each(function () {
                $(this).removeData('validator').removeData('unobtrusiveValidation');
            });
            $.validator.unobtrusive.parse(contentArea);
        }
    }
}

function cleanupModals() {
    if (typeof bootstrap !== 'undefined') {
        document.querySelectorAll('.modal.show').forEach(modalEl => {
            const instance = bootstrap.Modal.getInstance(modalEl);
            if (instance) {
                instance.hide();
            }
        });
    }
    document.querySelectorAll('.modal-backdrop').forEach(el => el.remove());
    document.body.classList.remove('modal-open');
    document.body.style.removeProperty('overflow');
    document.body.style.removeProperty('padding-right');
}

// ═══════════════════════════════════════════════════════
// Accelerated Navigation (PJAX / HTML-over-the-wire)
// Eliminates full page reloads and latency between sections
// ═══════════════════════════════════════════════════════
let progressBar = null;
let activeNavController = null;
let lastLocationKey = window.location.pathname + window.location.search;

function getProgressBar() {
    if (!progressBar) {
        progressBar = document.getElementById('page-progress-bar');
        if (!progressBar) {
            progressBar = document.createElement('div');
            progressBar.id = 'page-progress-bar';
            document.body.prepend(progressBar);
        }
    }
    return progressBar;
}

function startProgress() {
    const bar = getProgressBar();
    bar.style.transition = 'width 0.25s cubic-bezier(0.25, 0.46, 0.45, 0.94), opacity 0.15s ease';
    bar.classList.add('active');
    bar.style.width = '35%';
}

function setProgress(pct) {
    const bar = getProgressBar();
    bar.style.width = pct + '%';
}

function finishProgress() {
    const bar = getProgressBar();
    bar.style.width = '100%';
    setTimeout(() => {
        bar.classList.remove('active');
        setTimeout(() => {
            bar.style.width = '0%';
        }, 200);
    }, 150);
}

async function navigateTo(url, pushState = true) {
    const targetUrl = new URL(url, window.location.origin);

    if (activeNavController) {
        activeNavController.abort();
    }
    const controller = new AbortController();
    activeNavController = controller;

    startProgress();

    try {
        const response = await fetch(targetUrl.href, {
            headers: {
                'X-Requested-With': 'XMLHttpRequest'
            },
            signal: controller.signal
        });

        // If server redirected (e.g. session expired -> login), do native redirect
        if (response.redirected || (response.url && !response.url.includes(targetUrl.pathname))) {
            window.location.href = response.url || targetUrl.href;
            return;
        }

        if (!response.ok) {
            window.location.href = targetUrl.href;
            return;
        }

        setProgress(75);
        const html = await response.text();
        if (controller.signal.aborted) {
            return;
        }

        const parser = new DOMParser();
        const newDoc = parser.parseFromString(html, 'text/html');

        // Verify document structure matches
        const newContent = newDoc.querySelector('.content-area');
        const currentContent = document.querySelector('.content-area');

        if (!newContent || !currentContent) {
            window.location.href = targetUrl.href;
            return;
        }

        cleanupModals();

        // 1. Update Title
        if (newDoc.title) {
            document.title = newDoc.title;
        }

        // 2. Update Topbar Title & Actions
        const newPageTitle = newDoc.querySelector('.topbar .page-title');
        const currentPageTitle = document.querySelector('.topbar .page-title');
        if (newPageTitle && currentPageTitle) {
            currentPageTitle.innerHTML = newPageTitle.innerHTML;
        }

        const newTopbarActions = newDoc.querySelector('.topbar .topbar-actions');
        const currentTopbarActions = document.querySelector('.topbar .topbar-actions');
        if (newTopbarActions && currentTopbarActions) {
            currentTopbarActions.innerHTML = newTopbarActions.innerHTML;
        }

        // 3. Update Alerts
        const oldAlerts = document.querySelectorAll('.main-content > .apple-alert');
        oldAlerts.forEach(a => a.remove());

        const newAlerts = newDoc.querySelectorAll('.main-content > .apple-alert');
        const mainContent = document.querySelector('.main-content');
        if (mainContent && newAlerts.length > 0) {
            newAlerts.forEach(alertNode => {
                const imported = document.importNode(alertNode, true);
                mainContent.insertBefore(imported, currentContent);
            });
        }

        // 4. Update Main Content Area
        currentContent.innerHTML = newContent.innerHTML;
        currentContent.classList.remove('page-fade');
        void currentContent.offsetWidth; // trigger reflow
        currentContent.classList.add('page-fade');

        // 5. Sync Sidebar Nav Links Active State from server-rendered document
        const newNavLinks = Array.from(newDoc.querySelectorAll('.sidebar-nav .nav-link'));
        const currentNavLinks = document.querySelectorAll('.sidebar-nav .nav-link');
        if (newNavLinks.length === currentNavLinks.length) {
            currentNavLinks.forEach((link, idx) => {
                link.classList.toggle('active', newNavLinks[idx].classList.contains('active'));
            });
        }

        // 6. Update Browser History
        if (pushState && targetUrl.href !== window.location.href) {
            window.history.pushState({ pjax: true, href: targetUrl.href }, '', targetUrl.href);
        }
        lastLocationKey = targetUrl.pathname + targetUrl.search;

        // 7. Scroll to Top
        window.scrollTo(0, 0);

        // 8. Reinitialize Page Interactions
        initPageBehaviors();
        finishProgress();
    } catch (err) {
        if (err && err.name === 'AbortError') {
            return;
        }
        console.warn('Fast navigation fallback to browser load:', err);
        window.location.href = targetUrl.href;
    } finally {
        if (activeNavController === controller) {
            activeNavController = null;
        }
    }
}

document.addEventListener('DOMContentLoaded', () => {
    initPageBehaviors();

    // Intercept internal navigation link clicks
    document.addEventListener('click', (e) => {
        const link = e.target.closest('a');
        if (!link || !link.href) return;

        // Skip clicks with modifier keys (new tab, new window, etc.)
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || e.button !== 0) return;

        // Skip links explicitly marked to bypass
        if (link.hasAttribute('download') || link.getAttribute('target') === '_blank' || link.hasAttribute('data-no-pjax')) return;

        // Only intercept same-origin HTTP/HTTPS links
        const url = new URL(link.href, window.location.origin);
        if (url.origin !== window.location.origin) return;

        // Skip hash anchors or javascript:
        const rawHref = link.getAttribute('href') || '';
        if (url.pathname === window.location.pathname && url.search === window.location.search && url.hash) return;
        if (rawHref.startsWith('#') || rawHref.startsWith('javascript:')) return;

        // Skip non-page assets
        const ext = url.pathname.split('.').pop().toLowerCase();
        if (['css', 'js', 'ico', 'png', 'jpg', 'svg', 'woff', 'woff2', 'pdf', 'zip'].includes(ext)) return;

        e.preventDefault();
        navigateTo(url.href, true);
    });

    // Handle browser Back / Forward buttons
    window.addEventListener('popstate', () => {
        const currentKey = window.location.pathname + window.location.search;
        if (currentKey === lastLocationKey) {
            return;
        }
        navigateTo(window.location.href, false);
    });
});
