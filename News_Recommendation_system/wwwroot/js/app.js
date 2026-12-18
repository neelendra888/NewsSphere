const ALL_CATEGORIES = [
    "technology", "business", "sports", "science", "health", "entertainment", "general"
];

const FALLBACK_IMG = "https://images.unsplash.com/photo-1504711434969-e33886168f5c?w=900";

let state = {
    token: localStorage.getItem("nb_token") || null,
    user: JSON.parse(localStorage.getItem("nb_user") || "null"),
    feedArticles: [],
    recommendedArticles: [],
    heroSlides: [],
    heroIndex: 0,
    authMode: "login",
    selectedRegisterTopics: ["technology", "sports"],
    selectedEditTopics: []
};

document.addEventListener("DOMContentLoaded", () => {
    initTheme();
    renderTopicPickers();
    updateAuthUI();

    document.getElementById("searchInput").addEventListener("keydown", (e) => {
        if (e.key === "Enter") handleSearch();
    });

    document.addEventListener("click", (e) => {
        const dd = document.getElementById("categoryDropdown");
        if (!e.target.closest(".nav-dropdown")) dd.classList.add("hidden");
    });

    loadHomeData(false);
    setInterval(() => {
        if (state.heroSlides.length > 1) cycleHero(1);
    }, 6500);
});

// ── Theme Switcher (Light / Dark) ────────────────────────────
function initTheme() {
    const saved = localStorage.getItem("ns_theme") || "light";
    document.documentElement.setAttribute("data-theme", saved);
}

function toggleTheme() {
    const current = document.documentElement.getAttribute("data-theme") || "light";
    const next = current === "light" ? "dark" : "light";
    document.documentElement.setAttribute("data-theme", next);
    localStorage.setItem("ns_theme", next);
}

// ── Helpers ──────────────────────────────────────────────────
function authHeaders() {
    const h = { "Content-Type": "application/json" };
    if (state.token) h["Authorization"] = `Bearer ${state.token}`;
    return h;
}

function escapeHtml(text) {
    const d = document.createElement("div");
    d.textContent = text || "";
    return d.innerHTML;
}

function timeAgo(iso) {
    const mins = Math.max(1, Math.floor((Date.now() - new Date(iso).getTime()) / 60000));
    if (mins < 60) return `${mins} min ago`;
    const hrs = Math.floor(mins / 60);
    if (hrs < 24) return `${hrs} hr ago`;
    return `${Math.floor(hrs / 24)}d ago`;
}

function formatDate(iso) {
    return new Date(iso).toLocaleDateString("en-US", { month: "short", day: "numeric", year: "numeric" });
}

function showToast(msg) {
    const el = document.getElementById("toast");
    el.textContent = msg;
    el.classList.remove("hidden");
    clearTimeout(window._toastTimer);
    window._toastTimer = setTimeout(() => el.classList.add("hidden"), 2800);
}

function findArticleById(id) {
    return state.recommendedArticles.find(a => a.id === id)
        || state.feedArticles.find(a => a.id === id)
        || state.heroSlides.find(a => a.id === id);
}

// ── Navigation ───────────────────────────────────────────────
function setActiveNav(key) {
    document.querySelectorAll(".nav-pill").forEach(b => {
        b.classList.toggle("active", b.dataset.nav === key);
    });
}

function toggleCategoryDropdown(e) {
    e.stopPropagation();
    document.getElementById("categoryDropdown").classList.toggle("hidden");
}

async function navigateTo(view) {
    setActiveNav(view);
    const homeView = document.getElementById("homeView");
    const listView = document.getElementById("listView");

    if (view === "home") {
        listView.classList.add("hidden");
        homeView.classList.remove("hidden");
        return;
    }

    homeView.classList.add("hidden");
    listView.classList.remove("hidden");

    if (view === "trending") {
        document.getElementById("listViewTitle").textContent = "🔥 Trending News";
        document.getElementById("listViewSub").textContent = "Top headlines right now across all categories.";
        const list = state.feedArticles.length ? state.feedArticles : await fetchFeed("all", "");
        renderCardGrid("dedicatedGrid", list, false);
    } else if (view === "bookmarks") {
        if (!state.token) {
            navigateTo("home");
            openAuthModal("login");
            showToast("Please login to view your bookmarks.");
            return;
        }
        document.getElementById("listViewTitle").textContent = "🔖 Saved Bookmarks";
        document.getElementById("listViewSub").textContent = "Stories you saved to read later.";
        const res = await fetch("/api/news/bookmarks", { headers: authHeaders() });
        const list = res.ok ? await res.json() : [];
        state.feedArticles = mergeArticles(state.feedArticles, list);
        renderCardGrid("dedicatedGrid", list, false, "No bookmarks yet. Click the bookmark icon on any story!");
    } else if (view === "history") {
        if (!state.token) {
            navigateTo("home");
            openAuthModal("login");
            showToast("Please login to view reading history.");
            return;
        }
        document.getElementById("listViewTitle").textContent = "🕒 Reading History";
        document.getElementById("listViewSub").textContent = "Stories you read recently (used to personalize your feed).";
        const res = await fetch("/api/news/history", { headers: authHeaders() });
        const list = res.ok ? await res.json() : [];
        state.feedArticles = mergeArticles(state.feedArticles, list);
        renderCardGrid("dedicatedGrid", list, false, "No reading history yet. Open any article to begin!");
    }
}

function mergeArticles(existing, incoming) {
    const map = new Map(existing.map(a => [a.id, a]));
    incoming.forEach(a => map.set(a.id, a));
    return Array.from(map.values());
}

async function filterByCategory(cat) {
    document.getElementById("categoryDropdown").classList.add("hidden");
    navigateTo("home");
    setActiveNav("categories");
    document.getElementById("latestHeading").textContent =
        cat === "all" ? "Latest News" : `Latest in ${cat.charAt(0).toUpperCase() + cat.slice(1)}`;
    const articles = await fetchFeed(cat, "");
    renderCardGrid("latestGrid", articles.slice(0, 10), false);
    document.getElementById("latestSection").scrollIntoView({ behavior: "smooth" });
}

async function handleSearch() {
    const q = document.getElementById("searchInput").value.trim();
    if (!q) return;
    setActiveNav("categories");
    document.getElementById("homeView").classList.add("hidden");
    document.getElementById("listView").classList.remove("hidden");
    document.getElementById("listViewTitle").textContent = `🔍 Search: "${q}"`;
    document.getElementById("listViewSub").textContent = "Matching stories from live news & database.";
    const articles = await fetchFeed("all", q);
    renderCardGrid("dedicatedGrid", articles, false, `No stories found for "${q}".`);
}

// ── Data Loading ─────────────────────────────────────────────
async function loadHomeData(refreshLive = false) {
    const feed = await fetchFeed("all", "");
    state.feedArticles = feed;

    if (state.token) {
        const rec = await fetchRecommended(refreshLive);
        state.recommendedArticles = rec;
    } else {
        state.recommendedArticles = feed.slice(0, 4);
    }

    const heroSource = state.recommendedArticles.length ? state.recommendedArticles : feed;
    state.heroSlides = heroSource.slice(0, 4);
    state.heroIndex = 0;

    renderTicker(feed);
    renderHero();
    renderTrending(feed.slice(0, 5));
    renderCardGrid("recommendedGrid", state.recommendedArticles.slice(0, 4), Boolean(state.token));
    renderCardGrid("latestGrid", feed.slice(0, 10), false);
}

async function refreshAllLive() {
    showToast("Fetching latest live news...");
    await loadHomeData(true);
    showToast("Live news & recommendations updated!");
}

async function fetchFeed(category, query) {
    const params = new URLSearchParams({ category: category || "all" });
    if (query) params.set("query", query);
    const res = await fetch(`/api/news/feed?${params.toString()}`, { headers: authHeaders() });
    return res.ok ? await res.json() : [];
}

async function fetchRecommended(refresh = false) {
    const res = await fetch(`/api/news/recommended?refresh=${refresh}&limit=12`, { headers: authHeaders() });
    if (res.status === 401) {
        logout();
        return [];
    }
    return res.ok ? await res.json() : [];
}

// ── Rendering Sections ───────────────────────────────────────
function renderTicker(articles) {
    const container = document.getElementById("tickerContent");
    if (!articles.length) {
        container.textContent = "Welcome to NewsSphere — Smart News Recommendation System";
        return;
    }
    const items = articles.slice(0, 6).map(a =>
        `<span class="ticker-item" onclick="openReaderById(${a.id})">${escapeHtml(a.title)}</span> • `
    ).join("");
    container.innerHTML = items + items;
}

function renderHero() {
    if (!state.heroSlides.length) return;
    const a = state.heroSlides[state.heroIndex];
    document.getElementById("heroImg").src = a.imageUrl || FALLBACK_IMG;
    document.getElementById("heroImg").onerror = () => {
        document.getElementById("heroImg").src = FALLBACK_IMG;
    };
    document.getElementById("heroCat").textContent = a.category || "News";
    document.getElementById("heroTitle").textContent = a.title;
    document.getElementById("heroDesc").textContent = a.description || "Click to read the full story.";
    document.getElementById("heroDate").textContent = `📅 ${formatDate(a.publishedAt)}`;
    document.getElementById("heroReadTime").textContent = `🕒 ${timeAgo(a.publishedAt)}`;

    document.getElementById("heroDots").innerHTML = state.heroSlides.map((_, idx) =>
        `<span class="hero-dot ${idx === state.heroIndex ? "active" : ""}" onclick="event.stopPropagation(); setHero(${idx})"></span>`
    ).join("");
}

function cycleHero(dir) {
    if (!state.heroSlides.length) return;
    state.heroIndex = (state.heroIndex + dir + state.heroSlides.length) % state.heroSlides.length;
    renderHero();
}

function setHero(idx) {
    state.heroIndex = idx;
    renderHero();
}

function openHeroArticle() {
    const a = state.heroSlides[state.heroIndex];
    if (a) openReaderById(a.id);
}

function renderTrending(items) {
    const container = document.getElementById("trendingList");
    container.innerHTML = items.map((a, idx) => `
        <div class="trend-item" onclick="openReaderById(${a.id})">
            <span class="trend-rank">${idx + 1}</span>
            <img class="trend-thumb" src="${escapeHtml(a.imageUrl || FALLBACK_IMG)}" onerror="this.src='${FALLBACK_IMG}'" alt="" />
            <div class="trend-info">
                <div class="trend-title">${escapeHtml(a.title)}</div>
                <div class="trend-time">🕒 ${timeAgo(a.publishedAt)}</div>
            </div>
        </div>
    `).join("");
}

function renderCardGrid(elementId, articles, showScore, emptyText = "No articles available.") {
    const el = document.getElementById(elementId);
    if (!articles || !articles.length) {
        el.innerHTML = `<p style="color:var(--text-muted); font-size:13px; padding:20px 0;">${escapeHtml(emptyText)}</p>`;
        return;
    }

    el.innerHTML = articles.map(a => `
        <article class="mini-card">
            <div class="mini-card-img" onclick="openReaderById(${a.id})">
                <img src="${escapeHtml(a.imageUrl || FALLBACK_IMG)}" onerror="this.src='${FALLBACK_IMG}'" alt="News image" />
                <span class="mini-cat-badge">${escapeHtml(a.category)}</span>
                ${showScore && a.matchScore ? `<span class="mini-score-badge">★ ${a.matchScore}%</span>` : ""}
            </div>
            <div class="mini-card-body">
                <div class="mini-card-title" onclick="openReaderById(${a.id})">${escapeHtml(a.title)}</div>
                <div class="mini-card-foot">
                    <span>🕒 ${timeAgo(a.publishedAt)}</span>
                    <div class="card-btns">
                        <button class="sm-act ${a.isLiked ? "liked" : ""}" onclick="toggleInteract(${a.id}, 'Like', this)" title="Like">
                            ${a.isLiked ? "♥" : "♡"}
                        </button>
                        <button class="sm-act ${a.isBookmarked ? "bookmarked" : ""}" onclick="toggleInteract(${a.id}, 'Bookmark', this)" title="Bookmark">
                            ${a.isBookmarked ? "🔖" : "📑"}
                        </button>
                    </div>
                </div>
            </div>
        </article>
    `).join("");
}

// ── Reader & Interactions ────────────────────────────────────
async function openReaderById(id) {
    const a = findArticleById(id);
    if (!a) return;

    document.getElementById("readerCat").textContent = a.category || "news";
    document.getElementById("readerMeta").textContent = `${a.sourceName} • ${timeAgo(a.publishedAt)}`;
    document.getElementById("readerTitle").textContent = a.title;
    document.getElementById("readerBody").textContent =
        a.content || a.description || "Click below to open the original source article.";
    document.getElementById("readerLink").href = a.url;

    const reasonEl = document.getElementById("readerReason");
    if (a.matchReason) {
        reasonEl.textContent = `✦ ${a.matchScore}% Match — ${a.matchReason}`;
        reasonEl.classList.remove("hidden");
    } else {
        reasonEl.classList.add("hidden");
    }

    const imgEl = document.getElementById("readerImg");
    imgEl.src = a.imageUrl || FALLBACK_IMG;
    imgEl.classList.remove("hidden");

    document.getElementById("readerModal").classList.remove("hidden");

    if (state.token) {
        await postInteraction(a.id, "View");
        a.isViewed = true;
    }
}

async function toggleInteract(articleId, type, btn) {
    if (!state.token) {
        openAuthModal("login");
        showToast("Please login to like or bookmark stories.");
        return;
    }

    const res = await postInteraction(articleId, type);
    if (!res) return;

    const a = findArticleById(articleId);
    if (type === "Like") {
        if (a) a.isLiked = res.active;
        btn.classList.toggle("liked", res.active);
        btn.textContent = res.active ? "♥" : "♡";
        showToast(res.active ? "Liked! Recommendations updated." : "Like removed");
    } else if (type === "Bookmark") {
        if (a) a.isBookmarked = res.active;
        btn.classList.toggle("bookmarked", res.active);
        btn.textContent = res.active ? "🔖" : "📑";
        showToast(res.active ? "Saved to Bookmarks!" : "Removed from Bookmarks");
    }
    loadProfileInterests();
}

async function postInteraction(newsArticleId, type) {
    try {
        const res = await fetch("/api/news/interact", {
            method: "POST",
            headers: authHeaders(),
            body: JSON.stringify({ newsArticleId, type })
        });
        return res.ok ? await res.json() : null;
    } catch {
        return null;
    }
}

// ── Auth & Interests ─────────────────────────────────────────
function updateAuthUI() {
    const loggedIn = Boolean(state.token && state.user);
    document.getElementById("guestActions").classList.toggle("hidden", loggedIn);
    document.getElementById("userActions").classList.toggle("hidden", !loggedIn);

    if (loggedIn) {
        document.getElementById("userNameText").textContent = state.user.fullName;
        document.getElementById("userAvatar").textContent = (state.user.fullName || "U")[0].toUpperCase();
        loadProfileInterests();
    } else {
        document.getElementById("activeInterestPills").innerHTML = "";
    }
}

async function loadProfileInterests() {
    if (!state.token) return;
    try {
        const res = await fetch("/api/auth/me", { headers: authHeaders() });
        if (res.status === 401) { logout(); return; }
        if (!res.ok) return;
        const data = await res.json();
        state.selectedEditTopics = (data.interests || []).map(i => i.category);

        document.getElementById("activeInterestPills").innerHTML = (data.interests || [])
            .slice(0, 4)
            .map(i => `<span class="mini-tag">${escapeHtml(i.category)} ${i.weight}x</span>`)
            .join("");
    } catch { }
}

function handleInterestsClick() {
    if (!state.token) {
        openAuthModal("register");
        return;
    }
    openInterestsModal();
}

function renderTopicPickers() {
    const render = (id, list, fn) => {
        document.getElementById(id).innerHTML = ALL_CATEGORIES.map(c => `
            <button type="button" class="topic-chip ${list.includes(c) ? "selected" : ""}" onclick="${fn}('${c}', this)">
                ${c}
            </button>
        `).join("");
    };
    render("registerTopicPicker", state.selectedRegisterTopics, "toggleRegTopic");
    render("editTopicPicker", state.selectedEditTopics, "toggleEditTopic");
}

function toggleRegTopic(c, btn) {
    const i = state.selectedRegisterTopics.indexOf(c);
    if (i >= 0) state.selectedRegisterTopics.splice(i, 1);
    else state.selectedRegisterTopics.push(c);
    btn.classList.toggle("selected");
}

function toggleEditTopic(c, btn) {
    const i = state.selectedEditTopics.indexOf(c);
    if (i >= 0) state.selectedEditTopics.splice(i, 1);
    else state.selectedEditTopics.push(c);
    btn.classList.toggle("selected");
}

function openAuthModal(mode = "login") {
    switchAuthTab(mode);
    document.getElementById("authError").classList.add("hidden");
    document.getElementById("authModal").classList.remove("hidden");
}

function switchAuthTab(mode) {
    state.authMode = mode;
    const isReg = mode === "register";
    document.getElementById("tabLogin").classList.toggle("active", !isReg);
    document.getElementById("tabRegister").classList.toggle("active", isReg);
    document.getElementById("nameField").classList.toggle("hidden", !isReg);
    document.getElementById("regTopicsField").classList.toggle("hidden", !isReg);
    document.getElementById("authName").required = isReg;
    document.getElementById("authTitle").textContent = isReg ? "Join NewsSphere" : "Welcome Back";
    document.getElementById("authSub").textContent = isReg
        ? "Choose your favorite topics for smart recommendations"
        : "Sign in to access your personalized news feed";
    document.getElementById("authSubmitBtn").textContent = isReg ? "Create Account" : "Login";
}

async function submitAuth(e) {
    e.preventDefault();
    const errBox = document.getElementById("authError");
    errBox.classList.add("hidden");

    const fullName = document.getElementById("authName").value.trim();
    const email = document.getElementById("authEmail").value.trim();
    const password = document.getElementById("authPassword").value;

    const endpoint = state.authMode === "register" ? "/api/auth/register" : "/api/auth/login";
    const payload = state.authMode === "register"
        ? { fullName, email, password, interests: state.selectedRegisterTopics }
        : { email, password };

    try {
        const res = await fetch(endpoint, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(payload)
        });
        const raw = await res.text();
        let data = {};
        try { data = raw ? JSON.parse(raw) : {}; } catch { }

        if (!res.ok) {
            let msg = data.message || data.title;
            if (!msg && data.errors) msg = Object.values(data.errors).flat().join(" ");
            errBox.textContent = msg || `Error (${res.status})`;
            errBox.classList.remove("hidden");
            return;
        }

        state.token = data.token;
        state.user = { id: data.userId, fullName: data.fullName, email: data.email };
        localStorage.setItem("nb_token", data.token);
        localStorage.setItem("nb_user", JSON.stringify(state.user));

        closeModal("authModal");
        updateAuthUI();
        await loadHomeData(false);
        showToast(`Welcome, ${data.fullName}!`);
    } catch (err) {
        errBox.textContent = `Connection error: ${err.message}`;
        errBox.classList.remove("hidden");
    }
}

function openInterestsModal() {
    renderTopicPickers();
    document.getElementById("interestsModal").classList.remove("hidden");
}

async function saveInterests() {
    const res = await fetch("/api/auth/interests", {
        method: "PUT",
        headers: authHeaders(),
        body: JSON.stringify({ categories: state.selectedEditTopics })
    });
    if (!res.ok) {
        showToast("Could not save interests.");
        return;
    }
    closeModal("interestsModal");
    showToast("Interests updated!");
    await loadHomeData(true);
}

function logout() {
    state.token = null;
    state.user = null;
    localStorage.removeItem("nb_token");
    localStorage.removeItem("nb_user");
    updateAuthUI();
    navigateTo("home");
    loadHomeData(false);
    showToast("Logged out");
}

function closeModal(id) {
    document.getElementById(id).classList.add("hidden");
}
