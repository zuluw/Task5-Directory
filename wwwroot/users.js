const EMPTY_STRING = "";
const HTTP_UNAUTHORIZED = 401;
const MILLISECONDS_PER_SECOND = 1000;
const SECONDS_PER_MINUTE = 60;
const MINUTES_PER_HOUR = 60;
const HOURS_PER_DAY = 24;
const LOGIN_PAGE_PATH = "/login.html";
const SPARKLINE_WIDTH_PIXELS = 88;
const SPARKLINE_HEIGHT_PIXELS = 22;
const SPARKLINE_BAR_RADIUS = 1;
const SPARKLINE_MIN_BAR_LENGTH = 2;
const SPARKLINE_SUGGESTED_MAX = 3;
const SPARKLINE_ACTIVE_COLOR = "#6366f1";
const SPARKLINE_MUTED_COLOR = "#a1a1aa";
const SPARKLINE_ZERO_COLOR = "#e4e4e7";
const TOOLTIP_VERTICAL_GAP_PIXELS = 6;
const TOOLTIP_VIEWPORT_MARGIN_PIXELS = 8;
const CENTER_DIVISOR = 2;
const DATE_MIDDAY_UTC_SUFFIX = "T12:00:00Z";

const pageState = {
    users: [],
    selectedIds: new Set(),
    sortBy: "lastLogin",
    sortDirection: "desc",
    filterText: EMPTY_STRING,
    isBusy: false,
    sparklineCharts: []
};

document.addEventListener("DOMContentLoaded", initializeUsersPage);

async function initializeUsersPage() {
    lucide.createIcons();
    bindToolbarEvents();
    await loadCurrentUser();
    await loadUsers();
}

function bindToolbarEvents() {
    document.getElementById("logoutButton").addEventListener("click", handleLogout);
    document.getElementById("selectAllCheckbox").addEventListener("change", handleSelectAllChange);
    document.getElementById("blockButton").addEventListener("click", () => executeSelectionAction("/api/users/block"));
    document.getElementById("unblockButton").addEventListener("click", () => executeSelectionAction("/api/users/unblock"));
    document.getElementById("deleteButton").addEventListener("click", () => executeSelectionAction("/api/users/delete"));
    document.getElementById("deleteUnverifiedButton").addEventListener("click", handleDeleteUnverified);
    document.getElementById("filterInput").addEventListener("input", handleFilterInput);
    const sortButtons = document.querySelectorAll(".sort-header");
    sortButtons.forEach((button) => {
        button.addEventListener("click", () => handleSortClick(button.dataset.sort));
    });
}

async function sendAuthorizedRequest(url, options) {
    const response = await fetch(url, options);
    if (response.status === HTTP_UNAUTHORIZED) {
        window.location.href = LOGIN_PAGE_PATH;
        return null;
    }
    return response;
}

async function loadCurrentUser() {
    const response = await sendAuthorizedRequest("/api/users/me");
    if (!response || !response.ok) {
        return;
    }
    const currentUser = await response.json();
    const infoElement = document.getElementById("currentUserInfo");
    infoElement.textContent = `${currentUser.fullName} (${currentUser.email})`;
}

async function loadUsers() {
    const query = new URLSearchParams({
        sortBy: pageState.sortBy,
        sortDirection: pageState.sortDirection
    });
    const response = await sendAuthorizedRequest(`/api/users?${query.toString()}`);
    if (!response) {
        return;
    }
    if (!response.ok) {
        showBanner("Failed to load users.", true);
        return;
    }
    pageState.users = await response.json();
    pruneMissingSelections();
    renderTable();
    renderSortIndicators();
    updateToolbarState();
}

function pruneMissingSelections() {
    const validIds = new Set(pageState.users.map((user) => user.id));
    pageState.selectedIds.forEach((identifier) => {
        if (!validIds.has(identifier)) {
            pageState.selectedIds.delete(identifier);
        }
    });
}

function getVisibleUsers() {
    const search = pageState.filterText.trim().toLowerCase();
    if (!search) {
        return pageState.users;
    }
    return pageState.users.filter((user) => {
        return user.fullName.toLowerCase().includes(search)
            || user.email.toLowerCase().includes(search)
            || user.status.toLowerCase().includes(search);
    });
}

function renderTable() {
    const tbody = document.getElementById("usersTableBody");
    const emptyState = document.getElementById("emptyState");
    const visibleUsers = getVisibleUsers();
    destroySparklines();
    tbody.innerHTML = EMPTY_STRING;
    if (visibleUsers.length === 0) {
        emptyState.classList.remove("hidden");
    } else {
        emptyState.classList.add("hidden");
    }
    visibleUsers.forEach((user) => {
        tbody.appendChild(createUserRow(user));
    });
    syncSelectAllCheckbox(visibleUsers);
}

function createUserRow(user) {
    const isBlocked = user.status === "Blocked";
    const row = document.createElement("tr");
    row.className = pageState.selectedIds.has(user.id) ? "bg-zinc-50" : "bg-white hover:bg-zinc-50";
    row.appendChild(createCheckboxCell(user));
    const nameCell = document.createElement("td");
    nameCell.className = isBlocked
        ? "px-4 py-3 font-medium text-zinc-500 line-through whitespace-nowrap"
        : "px-4 py-3 font-medium text-zinc-900 whitespace-nowrap";
    nameCell.textContent = user.fullName;
    row.appendChild(nameCell);
    const emailCell = document.createElement("td");
    emailCell.className = isBlocked
        ? "px-4 py-3 text-zinc-500 whitespace-nowrap"
        : "px-4 py-3 text-zinc-600 whitespace-nowrap";
    emailCell.textContent = user.email;
    row.appendChild(emailCell);
    row.appendChild(createStatusCell(user.status));
    row.appendChild(createLastSeenCell(user));
    row.appendChild(createTimeCell(user.registeredAt));
    return row;
}

function createCheckboxCell(user) {
    const cell = document.createElement("td");
    cell.className = "px-4 py-3 text-center";
    const checkbox = document.createElement("input");
    checkbox.type = "checkbox";
    checkbox.checked = pageState.selectedIds.has(user.id);
    checkbox.setAttribute("aria-label", `Select ${user.email}`);
    checkbox.className = "w-4 h-4 rounded border-zinc-300 accent-zinc-900 cursor-pointer";
    checkbox.addEventListener("change", () => {
        if (checkbox.checked) {
            pageState.selectedIds.add(user.id);
        } else {
            pageState.selectedIds.delete(user.id);
        }
        renderTable();
        updateToolbarState();
    });
    cell.appendChild(checkbox);
    return cell;
}

function createStatusCell(status) {
    const cell = document.createElement("td");
    cell.className = "px-4 py-3 whitespace-nowrap";
    const badge = document.createElement("span");
    if (status === "Active") {
        badge.className = "inline-block px-2 py-0.5 rounded-md text-[13px] font-medium bg-emerald-50 text-emerald-700 border border-emerald-200";
    } else if (status === "Blocked") {
        badge.className = "inline-block px-2 py-0.5 rounded-md text-[13px] font-medium bg-rose-50 text-rose-700 border border-rose-200";
    } else {
        badge.className = "inline-block px-2 py-0.5 rounded-md text-[13px] font-medium bg-zinc-100 text-zinc-700 border border-zinc-200";
    }
    badge.textContent = status;
    cell.appendChild(badge);
    return cell;
}

function createLastSeenCell(user) {
    const cell = document.createElement("td");
    cell.className = "px-4 py-2.5 text-[13px] text-zinc-600 whitespace-nowrap";
    const timeText = document.createElement("div");
    if (!user.lastLoginAt) {
        timeText.textContent = "Never";
        timeText.title = "User has not signed in yet";
    } else {
        const date = new Date(user.lastLoginAt);
        timeText.textContent = formatRelativeTime(date);
        timeText.title = date.toLocaleString();
    }
    cell.appendChild(timeText);
    const canvas = document.createElement("canvas");
    canvas.width = SPARKLINE_WIDTH_PIXELS;
    canvas.height = SPARKLINE_HEIGHT_PIXELS;
    canvas.className = "mt-1 cursor-pointer";
    cell.appendChild(canvas);
    renderSparklineChart(canvas, user.dailyActivity || [], user.status === "Blocked");
    bindSparklineHoverEvents(canvas, user.dailyActivity || []);
    return cell;
}

function createTimeCell(isoValue) {
    const cell = document.createElement("td");
    cell.className = "px-4 py-3 text-[13px] text-zinc-600 whitespace-nowrap";
    if (!isoValue) {
        cell.textContent = "Never";
        cell.title = "User has not signed in yet";
        return cell;
    }
    const date = new Date(isoValue);
    cell.title = date.toLocaleString();
    cell.textContent = date.toLocaleDateString();
    return cell;
}

function formatRelativeTime(date) {
    const secondsAgo = Math.max(0, Math.floor((Date.now() - date.getTime()) / MILLISECONDS_PER_SECOND));
    if (secondsAgo < SECONDS_PER_MINUTE) {
        return "less than a minute ago";
    }
    const minutesAgo = Math.floor(secondsAgo / SECONDS_PER_MINUTE);
    if (minutesAgo < MINUTES_PER_HOUR) {
        return `${minutesAgo} min ago`;
    }
    const hoursAgo = Math.floor(minutesAgo / MINUTES_PER_HOUR);
    if (hoursAgo < HOURS_PER_DAY) {
        return `${hoursAgo} hr ago`;
    }
    const daysAgo = Math.floor(hoursAgo / HOURS_PER_DAY);
    return `${daysAgo} d ago`;
}

function destroySparklines() {
    hideSparklineTooltip();
    pageState.sparklineCharts.forEach((chart) => {
        chart.destroy();
    });
    pageState.sparklineCharts = [];
}

function getSparklineTooltipElement() {
    let tooltipElement = document.getElementById("sparklineTooltip");
    if (!tooltipElement) {
        tooltipElement = document.createElement("div");
        tooltipElement.id = "sparklineTooltip";
        tooltipElement.className = "hidden fixed z-50 pointer-events-none bg-zinc-900 text-white rounded-md px-2.5 py-1.5 text-[13px] whitespace-nowrap shadow-sm";
        tooltipElement.style.transform = "translate(-50%, -100%)";
        document.body.appendChild(tooltipElement);
    }
    return tooltipElement;
}

function hideSparklineTooltip() {
    const tooltipElement = document.getElementById("sparklineTooltip");
    if (tooltipElement) {
        tooltipElement.classList.add("hidden");
    }
}

function formatTooltipTimestamp(point) {
    if (!point.lastEventAt) {
        const dayDate = new Date(`${point.date}${DATE_MIDDAY_UTC_SUFFIX}`);
        const dayText = dayDate.toLocaleDateString("en-US", {
            month: "short",
            day: "numeric",
            year: "numeric"
        });
        return `${dayText} (no activity)`;
    }
    const eventDate = new Date(point.lastEventAt);
    return eventDate.toLocaleString("en-US", {
        month: "short",
        day: "numeric",
        year: "numeric",
        hour: "2-digit",
        minute: "2-digit"
    });
}

function bindSparklineHoverEvents(canvas, dailyActivity) {
    if (dailyActivity.length === 0) {
        return;
    }
    canvas.addEventListener("mousemove", (event) => {
        const canvasRect = canvas.getBoundingClientRect();
        const mouseX = event.clientX - canvasRect.left;
        const barIndex = Math.min(
            dailyActivity.length - 1,
            Math.max(0, Math.floor((mouseX / canvasRect.width) * dailyActivity.length))
        );
        const point = dailyActivity[barIndex];
        const tooltipElement = getSparklineTooltipElement();
        tooltipElement.textContent = formatTooltipTimestamp(point);
        const barCenterX = canvasRect.left + ((barIndex + 0.5) / dailyActivity.length) * canvasRect.width;
        const barTopY = canvasRect.top - TOOLTIP_VERTICAL_GAP_PIXELS;
        tooltipElement.style.left = `${barCenterX}px`;
        tooltipElement.style.top = `${barTopY}px`;
        tooltipElement.classList.remove("hidden");
    });
    canvas.addEventListener("mouseleave", () => {
        hideSparklineTooltip();
    });
}

function renderSparklineChart(canvas, dailyActivity, isBlocked) {
    if (typeof Chart === "undefined" || dailyActivity.length === 0) {
        return;
    }
    const labels = dailyActivity.map((point) => point.date);
    const counts = dailyActivity.map((point) => point.count);
    const barColors = counts.map((count) => {
        if (count === 0) {
            return SPARKLINE_ZERO_COLOR;
        }
        return isBlocked ? SPARKLINE_MUTED_COLOR : SPARKLINE_ACTIVE_COLOR;
    });
    const chartInstance = new Chart(canvas, {
        type: "bar",
        data: {
            labels: labels,
            datasets: [{
                data: counts,
                backgroundColor: barColors,
                borderRadius: SPARKLINE_BAR_RADIUS,
                minBarLength: SPARKLINE_MIN_BAR_LENGTH
            }]
        },
        options: {
            responsive: false,
            animation: false,
            plugins: {
                legend: { display: false },
                tooltip: { enabled: false }
            },
            scales: {
                x: { display: false },
                y: {
                    display: false,
                    beginAtZero: true,
                    suggestedMax: SPARKLINE_SUGGESTED_MAX
                }
            }
        }
    });
    pageState.sparklineCharts.push(chartInstance);
}

function syncSelectAllCheckbox(visibleUsers) {
    const selectAllCheckbox = document.getElementById("selectAllCheckbox");
    if (visibleUsers.length === 0) {
        selectAllCheckbox.checked = false;
        selectAllCheckbox.indeterminate = false;
        return;
    }
    const selectedVisibleCount = visibleUsers.filter((user) => pageState.selectedIds.has(user.id)).length;
    selectAllCheckbox.checked = selectedVisibleCount === visibleUsers.length;
    selectAllCheckbox.indeterminate = selectedVisibleCount > 0 && selectedVisibleCount < visibleUsers.length;
}

function handleSelectAllChange(event) {
    const visibleUsers = getVisibleUsers();
    if (event.target.checked) {
        visibleUsers.forEach((user) => pageState.selectedIds.add(user.id));
    } else {
        visibleUsers.forEach((user) => pageState.selectedIds.delete(user.id));
    }
    renderTable();
    updateToolbarState();
}

function handleFilterInput(event) {
    pageState.filterText = event.target.value;
    renderTable();
    updateToolbarState();
}

async function handleSortClick(columnName) {
    if (pageState.sortBy === columnName) {
        pageState.sortDirection = pageState.sortDirection === "asc" ? "desc" : "asc";
    } else {
        pageState.sortBy = columnName;
        pageState.sortDirection = "asc";
    }
    await loadUsers();
}

function renderSortIndicators() {
    const headers = document.querySelectorAll(".sort-header");
    headers.forEach((button) => {
        const indicator = button.querySelector(".sort-indicator");
        if (button.dataset.sort === pageState.sortBy) {
            indicator.innerHTML = pageState.sortDirection === "asc"
                ? "<i data-lucide=\"arrow-up\" class=\"w-3 h-3 text-zinc-900\"></i>"
                : "<i data-lucide=\"arrow-down\" class=\"w-3 h-3 text-zinc-900\"></i>";
        } else {
            indicator.innerHTML = "<i data-lucide=\"arrow-up-down\" class=\"w-3 h-3 text-zinc-400\"></i>";
        }
    });
    lucide.createIcons();
}

function updateToolbarState() {
    const hasSelection = pageState.selectedIds.size > 0;
    const hasUnverified = pageState.users.some((user) => user.status === "Unverified");
    document.getElementById("blockButton").disabled = pageState.isBusy || !hasSelection;
    document.getElementById("unblockButton").disabled = pageState.isBusy || !hasSelection;
    document.getElementById("deleteButton").disabled = pageState.isBusy || !hasSelection;
    document.getElementById("deleteUnverifiedButton").disabled = pageState.isBusy || !hasUnverified;
}

async function executeSelectionAction(endpointUrl) {
    if (pageState.isBusy || pageState.selectedIds.size === 0) {
        return;
    }
    pageState.isBusy = true;
    updateToolbarState();
    try {
        const response = await sendAuthorizedRequest(endpointUrl, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ userIds: Array.from(pageState.selectedIds) })
        });
        if (!response) {
            return;
        }
        const payload = await response.json();
        if (!response.ok) {
            showBanner(payload.error || "Operation failed.", true);
            return;
        }
        showBanner(payload.message || "Done.", false);
        pageState.selectedIds.clear();
        await loadUsers();
    } catch {
        showBanner("Network error while performing action.", true);
    } finally {
        pageState.isBusy = false;
        updateToolbarState();
    }
}

async function handleDeleteUnverified() {
    if (pageState.isBusy) {
        return;
    }
    pageState.isBusy = true;
    updateToolbarState();
    try {
        const response = await sendAuthorizedRequest("/api/users/delete-unverified", {
            method: "POST"
        });
        if (!response) {
            return;
        }
        const payload = await response.json();
        if (!response.ok) {
            showBanner(payload.error || "Operation failed.", true);
            return;
        }
        showBanner(payload.message || "Done.", false);
        await loadUsers();
    } catch {
        showBanner("Network error while deleting unverified users.", true);
    } finally {
        pageState.isBusy = false;
        updateToolbarState();
    }
}

async function handleLogout() {
    await fetch("/api/auth/logout", { method: "POST" });
    window.location.href = LOGIN_PAGE_PATH;
}

function showBanner(message, isError) {
    const banner = document.getElementById("statusBanner");
    banner.textContent = message;
    banner.className = isError
        ? "rounded-lg border px-4 py-2.5 text-[13px] font-medium bg-rose-50 border-rose-200 text-rose-700"
        : "rounded-lg border px-4 py-2.5 text-[13px] font-medium bg-emerald-50 border-emerald-200 text-emerald-700";
}
