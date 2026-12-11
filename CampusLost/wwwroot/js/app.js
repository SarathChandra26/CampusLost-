const CampusLostApp = (() => {
    const AUTH_STORAGE_KEY = "campuslost_auth";

    function getAuth() {
        try {
            const raw = localStorage.getItem(AUTH_STORAGE_KEY);
            if (!raw) return null;
            const parsed = JSON.parse(raw);
            if (parsed.expiresAt && new Date(parsed.expiresAt) <= new Date()) {
                localStorage.removeItem(AUTH_STORAGE_KEY);
                return null;
            }
            return parsed;
        } catch {
            return null;
        }
    }

    function setAuth(authData) {
        localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(authData));
    }

    function logout() {
        localStorage.removeItem(AUTH_STORAGE_KEY);
        window.location.href = "/login.html";
    }

    function requireAuth(requiredRole = null) {
        const auth = getAuth();
        if (!auth || !auth.token) {
            window.location.href = "/login.html";
            return null;
        }
        if (requiredRole && auth.role !== requiredRole) {
            window.location.href = auth.role === "Admin" ? "/admin.html" : "/dashboard.html";
            return null;
        }
        return auth;
    }

    async function apiFetch(url, options = {}) {
        const auth = getAuth();
        const headers = new Headers(options.headers || {});

        if (auth && auth.token) {
            headers.set("Authorization", `Bearer ${auth.token}`);
        }

        if (options.body && !(options.body instanceof FormData) && !headers.has("Content-Type")) {
            headers.set("Content-Type", "application/json");
        }

        const response = await fetch(url, {
            ...options,
            headers
        });

        let payload = null;
        const contentType = response.headers.get("content-type") || "";
        if (contentType.includes("application/json")) {
            payload = await response.json();
        }

        if (response.status === 401 && !options.skipAuthRedirect) {
            localStorage.removeItem(AUTH_STORAGE_KEY);
            window.location.href = "/login.html";
            throw new Error("Session expired. Please sign in again.");
        }

        if (!response.ok) {
            const errMsg = payload?.message ||
                (Array.isArray(payload?.errors) ? payload.errors.join(" ") : null) ||
                extractValidationErrors(payload) ||
                `Request failed with status ${response.status}`;
            throw new Error(errMsg);
        }

        return payload;
    }

    function extractValidationErrors(payload) {
        if (!payload || !payload.errors || typeof payload.errors !== "object") return null;
        const messages = [];
        for (const key of Object.keys(payload.errors)) {
            const list = payload.errors[key];
            if (Array.isArray(list)) {
                messages.push(...list);
            }
        }
        return messages.length > 0 ? messages.join(" ") : null;
    }

    function escapeHtml(text) {
        if (text === null || text === undefined) return "";
        return String(text)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;")
            .replace(/'/g, "&#39;");
    }

    function formatDate(dateString) {
        if (!dateString) return "-";
        const date = new Date(dateString);
        if (Number.isNaN(date.getTime())) return "-";
        return date.toLocaleDateString("en-US", {
            year: "numeric",
            month: "short",
            day: "numeric"
        });
    }

    function getImageUrl(imagePath) {
        return imagePath && imagePath.trim().length > 0
            ? imagePath
            : "/images/placeholder.svg";
    }

    function getTypeBadge(itemType) {
        if (itemType === "Lost") {
            return `<span class="badge badge-lost">Lost</span>`;
        }
        return `<span class="badge badge-found">Found</span>`;
    }

    function getStatusBadge(status) {
        const key = (status || "").toLowerCase();
        if (key === "active") return `<span class="badge badge-active">Active</span>`;
        if (key === "claimed") return `<span class="badge badge-claimed">Claimed</span>`;
        if (key === "recovered") return `<span class="badge badge-recovered">Recovered</span>`;
        if (key === "pending") return `<span class="badge badge-pending">Pending</span>`;
        if (key === "approved") return `<span class="badge badge-approved">Approved</span>`;
        if (key === "rejected") return `<span class="badge badge-rejected">Rejected</span>`;
        return `<span class="badge bg-secondary">${escapeHtml(status)}</span>`;
    }

    async function loadLookups() {
        const [categories, locations] = await Promise.all([
            apiFetch("/api/lookups/categories", { skipAuthRedirect: true }),
            apiFetch("/api/lookups/locations", { skipAuthRedirect: true })
        ]);
        return { categories, locations };
    }

    function renderNavbar(activePage) {
        const container = document.getElementById("navbar-container");
        if (!container) return;

        const auth = getAuth();
        const isLoggedIn = Boolean(auth && auth.token);
        const isAdmin = isLoggedIn && auth.role === "Admin";

        container.innerHTML = `
            <nav class="navbar navbar-expand-lg navbar-dark cl-navbar">
                <div class="container">
                    <a class="navbar-brand d-flex align-items-center gap-2" href="/index.html">
                        <span class="bg-white text-dark rounded px-2 py-0 fw-bold" style="color:#17365D !important; font-size:0.9rem;">CL</span>
                        <span>CampusLost</span>
                    </a>
                    <button class="navbar-toggler" type="button" data-bs-toggle="collapse" data-bs-target="#clNavbarNav" aria-controls="clNavbarNav" aria-expanded="false" aria-label="Toggle navigation">
                        <span class="navbar-toggler-icon"></span>
                    </button>
                    <div class="collapse navbar-collapse" id="clNavbarNav">
                        <ul class="navbar-nav me-auto mb-2 mb-lg-0">
                            <li class="nav-item">
                                <a class="nav-link ${activePage === "home" ? "active" : ""}" href="/index.html">Home</a>
                            </li>
                            <li class="nav-item">
                                <a class="nav-link ${activePage === "browse" ? "active" : ""}" href="/browse.html">Browse Items</a>
                            </li>
                            ${isLoggedIn ? `
                            <li class="nav-item">
                                <a class="nav-link ${activePage === "report" ? "active" : ""}" href="/report.html">Report Item</a>
                            </li>
                            <li class="nav-item">
                                <a class="nav-link ${activePage === "dashboard" ? "active" : ""}" href="/dashboard.html">
                                    Dashboard <span id="nav-unread-badge" class="badge bg-warning text-dark ms-1 d-none">0</span>
                                </a>
                            </li>
                            ` : ""}
                            ${isAdmin ? `
                            <li class="nav-item">
                                <a class="nav-link ${activePage === "admin" ? "active" : ""}" href="/admin.html">Admin Portal</a>
                            </li>
                            ` : ""}
                        </ul>
                        <div class="d-flex align-items-center gap-2">
                            ${isLoggedIn ? `
                                <span class="text-white-50 small me-2 d-none d-lg-inline">
                                    Signed in as <strong class="text-white">${escapeHtml(auth.fullName)}</strong> (${escapeHtml(auth.role)})
                                </span>
                                <button id="btn-logout" class="btn btn-sm btn-outline-light" type="button">Sign Out</button>
                            ` : `
                                <a href="/login.html" class="btn btn-sm btn-outline-light ${activePage === "login" ? "active" : ""}">Sign In</a>
                                <a href="/register.html" class="btn btn-sm btn-light text-dark fw-semibold">Student Register</a>
                            `}
                        </div>
                    </div>
                </div>
            </nav>
        `;

        const logoutBtn = document.getElementById("btn-logout");
        if (logoutBtn) {
            logoutBtn.addEventListener("click", logout);
        }

        if (isLoggedIn) {
            refreshUnreadBadge();
        }
    }

    async function refreshUnreadBadge() {
        const badge = document.getElementById("nav-unread-badge");
        if (!badge) return;
        try {
            const data = await apiFetch("/api/notifications", { skipAuthRedirect: true });
            if (data && data.unreadCount > 0) {
                badge.textContent = data.unreadCount;
                badge.classList.remove("d-none");
            } else {
                badge.classList.add("d-none");
            }
        } catch {
            // Ignore badge fetch errors silently
        }
    }

    function renderFooter() {
        const container = document.getElementById("footer-container");
        if (!container) return;

        container.innerHTML = `
            <footer class="cl-footer">
                <div class="container d-flex flex-column flex-md-row justify-content-between align-items-center gap-2">
                    <div>
                        <strong style="color:#17365D;">CampusLost</strong> &mdash; University Student Affairs &amp; Campus Lost &amp; Found Portal
                    </div>
                    <div>
                        <a href="/browse.html" class="text-decoration-none me-3" style="color:#17365D;">Browse Reports</a>
                        <a href="/swagger" target="_blank" class="text-decoration-none" style="color:#17365D;">API Docs (Swagger)</a>
                    </div>
                </div>
            </footer>
        `;
    }

    return {
        getAuth,
        setAuth,
        logout,
        requireAuth,
        apiFetch,
        escapeHtml,
        formatDate,
        getImageUrl,
        getTypeBadge,
        getStatusBadge,
        loadLookups,
        renderNavbar,
        refreshUnreadBadge,
        renderFooter
    };
})();
