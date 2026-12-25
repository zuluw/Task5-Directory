const EMPTY_STRING = "";
const VERIFIED_PARAM_NAME = "verified";
const USER_ID_PARAM_NAME = "userId";
const TOKEN_PARAM_NAME = "token";

document.addEventListener("DOMContentLoaded", initializeAuthPage);

function initializeAuthPage() {
    lucide.createIcons();
    const loginForm = document.getElementById("loginForm");
    if (loginForm) {
        bindPasswordToggle("toggleLoginPassword", "loginPassword");
        loginForm.addEventListener("submit", handleLoginSubmit);
        showVerificationQueryStatus();
    }
    const registerForm = document.getElementById("registerForm");
    if (registerForm) {
        bindPasswordToggle("toggleRegisterPassword", "registerPassword");
        registerForm.addEventListener("submit", handleRegisterSubmit);
    }
    const forgotPasswordForm = document.getElementById("forgotPasswordForm");
    if (forgotPasswordForm) {
        forgotPasswordForm.addEventListener("submit", handleForgotPasswordSubmit);
    }
    const resetPasswordForm = document.getElementById("resetPasswordForm");
    if (resetPasswordForm) {
        bindPasswordToggle("toggleNewPassword", "newPassword");
        resetPasswordForm.addEventListener("submit", handleResetPasswordSubmit);
    }
}

function bindPasswordToggle(buttonId, inputId) {
    const button = document.getElementById(buttonId);
    const input = document.getElementById(inputId);
    button.addEventListener("click", () => {
        const isPassword = input.type === "password";
        input.type = isPassword ? "text" : "password";
        button.innerHTML = isPassword
            ? "<i data-lucide=\"eye-off\" class=\"w-4 h-4\"></i>"
            : "<i data-lucide=\"eye\" class=\"w-4 h-4\"></i>";
        lucide.createIcons();
    });
}

function showVerificationQueryStatus() {
    const parameters = new URLSearchParams(window.location.search);
    const verifiedValue = parameters.get(VERIFIED_PARAM_NAME);
    const resetValue = parameters.get("reset");
    if (verifiedValue === "true") {
        showStatus("Email confirmed. You can sign in now.", false);
    } else if (verifiedValue === "false") {
        showStatus("Confirmation link is invalid or expired.", true);
    } else if (resetValue === "true") {
        showStatus("Password updated. You can sign in now.", false);
    }
}

async function handleLoginSubmit(event) {
    event.preventDefault();
    clearStatus();
    const submitButton = document.getElementById("loginSubmitButton");
    const email = document.getElementById("loginEmail").value.trim();
    const password = document.getElementById("loginPassword").value;
    submitButton.disabled = true;
    try {
        const response = await fetch("/api/auth/login", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ email: email, password: password })
        });
        const payload = await response.json();
        if (!response.ok) {
            showStatus(payload.error || "Sign in failed.", true);
            return;
        }
        window.location.href = "/";
    } catch {
        showStatus("Unable to reach server.", true);
    } finally {
        submitButton.disabled = false;
    }
}

async function handleRegisterSubmit(event) {
    event.preventDefault();
    clearStatus();
    hideElement("verificationBox");
    const submitButton = document.getElementById("registerSubmitButton");
    const fullName = document.getElementById("registerFullName").value.trim();
    const email = document.getElementById("registerEmail").value.trim();
    const password = document.getElementById("registerPassword").value;
    submitButton.disabled = true;
    try {
        const response = await fetch("/api/auth/register", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ fullName: fullName, email: email, password: password })
        });
        const payload = await response.json();
        if (!response.ok) {
            showStatus(payload.error || "Registration failed.", true);
            return;
        }
        showStatus(payload.message || "Registration complete.", false);
        showLinkBox("verificationBox", "verificationLink", payload.verificationUrl);
        document.getElementById("registerForm").reset();
    } catch {
        showStatus("Unable to reach server.", true);
    } finally {
        submitButton.disabled = false;
    }
}

async function handleForgotPasswordSubmit(event) {
    event.preventDefault();
    clearStatus();
    hideElement("resetLinkBox");
    const submitButton = document.getElementById("forgotSubmitButton");
    const email = document.getElementById("forgotEmail").value.trim();
    submitButton.disabled = true;
    try {
        const response = await fetch("/api/auth/forgot-password", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ email: email })
        });
        const payload = await response.json();
        if (!response.ok) {
            showStatus(payload.error || "Request failed.", true);
            return;
        }
        showStatus(payload.message || "Reset link sent.", false);
        showLinkBox("resetLinkBox", "resetLinkAnchor", payload.resetUrl);
    } catch {
        showStatus("Unable to reach server.", true);
    } finally {
        submitButton.disabled = false;
    }
}

async function handleResetPasswordSubmit(event) {
    event.preventDefault();
    clearStatus();
    const parameters = new URLSearchParams(window.location.search);
    const userId = parameters.get(USER_ID_PARAM_NAME) || EMPTY_STRING;
    const token = parameters.get(TOKEN_PARAM_NAME) || EMPTY_STRING;
    const newPassword = document.getElementById("newPassword").value;
    const submitButton = document.getElementById("resetSubmitButton");
    submitButton.disabled = true;
    try {
        const response = await fetch("/api/auth/reset-password", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ userId: userId, token: token, newPassword: newPassword })
        });
        const payload = await response.json();
        if (!response.ok) {
            showStatus(payload.error || "Failed to update password.", true);
            return;
        }
        window.location.href = "/login.html?reset=true";
        document.getElementById("resetPasswordForm").reset();
    } catch {
        showStatus("Unable to reach server.", true);
    } finally {
        submitButton.disabled = false;
    }
}

function showLinkBox(boxId, linkId, url) {
    if (!url) {
        return;
    }
    const box = document.getElementById(boxId);
    const link = document.getElementById(linkId);
    link.href = url;
    box.classList.remove("hidden");
}

function hideElement(elementId) {
    const element = document.getElementById(elementId);
    if (element) {
        element.classList.add("hidden");
    }
}

function showStatus(message, isError) {
    const banner = document.getElementById("statusMessage");
    banner.textContent = message;
    banner.className = isError
        ? "mb-4 rounded-lg border px-3 py-2.5 text-[13px] bg-rose-50 border-rose-200 text-rose-700"
        : "mb-4 rounded-lg border px-3 py-2.5 text-[13px] bg-emerald-50 border-emerald-200 text-emerald-700";
}

function clearStatus() {
    const banner = document.getElementById("statusMessage");
    banner.textContent = EMPTY_STRING;
    banner.className = "hidden";
}
