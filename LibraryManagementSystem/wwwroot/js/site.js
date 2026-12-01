/**
 * Library Management System — Interactive Behaviors & Server-Assisted Partial Navigation
 */

let validationScriptsPromise = null;

function loadScriptOnce(src) {
    const existing = document.querySelector(`script[src^="${src}"]`);
    if (existing) {
        return Promise.resolve();
    }
    return new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.src = src;
        script.async = false;
        script.onload = () => resolve();
        script.onerror = () => reject(new Error(`Failed to load script: ${src}`));
        document.body.appendChild(script);
    });
}

function ensureValidationInitialized(container) {
    if (!container || !container.querySelector('form [data-val="true"]')) {
        return;
    }

    const parseValidation = () => {
        if (window.jQuery && $.validator && $.validator.unobtrusive) {
            $(container).find('form').each(function () {
                $(this).removeData('validator').removeData('unobtrusiveValidation');
            });
            $.validator.unobtrusive.parse(container);
        }
    };

    if (window.jQuery && $.validator && $.validator.unobtrusive) {
        parseValidation();
        return;
    }

    if (!validationScriptsPromise) {
        validationScriptsPromise = loadScriptOnce('/lib/jquery-validation/jquery.validate.min.js')
            .then(() => loadScriptOnce('/lib/jquery-validation-unobtrusive/jquery.validate.unobtrusive.min.js'));
    }

    validationScriptsPromise.then(parseValidation).catch(() => {
        validationScriptsPromise = null;
    });
}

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

    // 4. Initialize client-side validation only when the current view has validated forms
    ensureValidationInitialized(document.querySelector('.content-area'));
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
// Server-Assisted Partial Navigation
// Requests only .content-area HTML from the server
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

function showProgress() {
    const bar = getProgressBar();
    bar.style.width = '65%';
    bar.classList.add('active');
}

function hideProgress() {
    if (!progressBar) return;
    progressBar.classList.remove('active');
    progressBar.style.width = '0%';
}

function updateActiveSidebarLink(pathname) {
    const normalizedPath = pathname.toLowerCase();
    document.querySelectorAll('.sidebar-nav .nav-link').forEach(link => {
        const linkPath = new URL(link.href, window.location.origin).pathname.toLowerCase();
        const isActive = linkPath === '/'
            ? (normalizedPath === '/' || normalizedPath === '/dashboard' || normalizedPath.startsWith('/dashboard/'))
            : (normalizedPath === linkPath || normalizedPath.startsWith(linkPath + '/'));
        link.classList.toggle('active', isActive);
    });
}

function decodeHeaderValue(value) {
    if (!value) return '';
    try {
        return decodeURIComponent(value);
    } catch {
        return value;
    }
}

async function navigateTo(url, pushState = true) {
    const targetUrl = new URL(url, window.location.origin);

    if (activeNavController) {
        activeNavController.abort();
    }
    const controller = new AbortController();
    activeNavController = controller;

    showProgress();

    try {
        const response = await fetch(targetUrl.href, {
            headers: {
                'X-Partial-Request': 'true'
            },
            signal: controller.signal
        });

        // Fall back to full navigation on redirects (e.g. expired auth -> Login), errors, or non-partial responses
        if (response.redirected) {
            window.location.href = response.url || targetUrl.href;
            return;
        }

        if (!response.ok) {
            window.location.href = targetUrl.href;
            return;
        }

        if (response.headers.get('X-Partial-Response') !== 'true') {
            window.location.href = response.url || targetUrl.href;
            return;
        }

        const html = await response.text();
        if (controller.signal.aborted) {
            return;
        }

        // Guard against unexpected full-document or login HTML
        const headSlice = html.slice(0, 512).toLowerCase();
        if (headSlice.includes('<!doctype') || headSlice.includes('<html')) {
            window.location.href = response.url || targetUrl.href;
            return;
        }

        const currentContent = document.querySelector('.content-area');
        if (!currentContent) {
            window.location.href = targetUrl.href;
            return;
        }

        cleanupModals();

        // Clear any alerts from the previous page
        document.querySelectorAll('.main-content > .apple-alert').forEach(a => a.remove());

        // 1. Replace only .content-area
        currentContent.innerHTML = html;

        // 2. Update Document Title & Topbar Page Title
        const docTitle = decodeHeaderValue(response.headers.get('X-Document-Title'));
        if (docTitle) {
            document.title = docTitle;
        }

        const pageTitle = decodeHeaderValue(response.headers.get('X-Page-Title'));
        const currentPageTitle = document.querySelector('.topbar .page-title');
        if (pageTitle && currentPageTitle) {
            currentPageTitle.textContent = pageTitle;
        }

        // 3. Update Topbar Page Actions if provided by the partial
        const currentTopbarActions = document.querySelector('.topbar .topbar-actions');
        const actionsTemplate = currentContent.querySelector('template[data-page-actions]');
        if (currentTopbarActions) {
            if (actionsTemplate) {
                currentTopbarActions.innerHTML = actionsTemplate.innerHTML;
                actionsTemplate.remove();
            } else {
                currentTopbarActions.innerHTML = '';
            }
        } else if (actionsTemplate) {
            actionsTemplate.remove();
        }

        // 4. Update Active Sidebar Navigation
        updateActiveSidebarLink(targetUrl.pathname);

        // 5. Update Browser History
        if (pushState && targetUrl.href !== window.location.href) {
            window.history.pushState({ partialNav: true, href: targetUrl.href }, '', targetUrl.href);
        }
        lastLocationKey = targetUrl.pathname + targetUrl.search;

        // 6. Scroll to top and preserve accessible focus
        window.scrollTo(0, 0);
        currentContent.focus({ preventScroll: true });

        // 7. Reinitialize page-specific behaviors
        initPageBehaviors();
        hideProgress();
    } catch (err) {
        if (err && err.name === 'AbortError') {
            return;
        }
        hideProgress();
        window.location.href = targetUrl.href;
    } finally {
        if (activeNavController === controller) {
            activeNavController = null;
        }
    }
}

document.addEventListener('DOMContentLoaded', () => {
    initPageBehaviors();

    // Intercept same-origin internal GET navigation links
    document.addEventListener('click', (e) => {
        const link = e.target.closest('a');
        if (!link || !link.href) return;

        // Skip clicks with modifier keys (new tab, new window, etc.)
        if (e.ctrlKey || e.metaKey || e.shiftKey || e.altKey || e.button !== 0) return;

        // Skip links explicitly marked to bypass
        if (link.hasAttribute('download') || link.getAttribute('target') === '_blank' || link.hasAttribute('data-no-partial')) return;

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
