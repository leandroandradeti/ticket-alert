(() => {
  "use strict";

  const host = window.chrome?.webview;
  const state = {
    user: null,
    tickets: [],
    events: [],
    priority: "all",
    status: "all",
    monitorFilter: "all",
    dashboardOpen: false,
    search: "",
    theme: "light",
    connected: false,
    update: null
  };
  const pending = new Map();
  const elements = Object.fromEntries([
    "windowBar", "loginView", "monitorView", "workspace", "loginForm", "username", "password", "rememberUser",
    "rememberPassword", "loginMessage", "loginSubmit", "togglePassword", "appVersion",
    "monitorConnectionDot", "monitorTime", "monitorUnreadCount", "monitorAllCount",
    "monitorFeed", "monitorEmpty", "monitorMarkAllRead", "monitorHeading",
    "connectionDot", "connectionText", "lastSync", "ticketList", "emptyState",
    "resultCount", "metricTotal", "metricOpen", "metricPending", "metricCritical",
    "sideOpenCount", "sidePendingCount", "sideCriticalCount", "navTicketCount",
    "navUnreadCount", "statusAllCount", "searchInput", "clearSearch", "activityList",
    "activityEmpty", "activityFooterText", "notificationCount", "notificationList",
    "notificationEmpty", "notificationDrawer", "drawerBackdrop", "drawerSubtitle",
    "ticketDialog", "ticketDialogTitle", "ticketDialogBody", "settingsDialog",
    "startupToggle", "settingsVersion", "updateStatus", "updateNotes", "installUpdate",
    "toastRegion", "maximizeButton"
  ].map(id => [id, document.getElementById(id)]));

  function request(type, values = {}) {
    if (!host) {
      return Promise.reject(new Error("A interface precisa ser aberta pelo aplicativo IT Support Monitor."));
    }

    const requestId = globalThis.crypto?.randomUUID?.() ?? `${Date.now()}-${Math.random().toString(16).slice(2)}`;
    return new Promise((resolve, reject) => {
      const timeout = window.setTimeout(() => {
        pending.delete(requestId);
        reject(new Error("O aplicativo não respondeu. Tente novamente."));
      }, 15000);
      pending.set(requestId, { resolve, reject, timeout });
      host.postMessage({ type, requestId, ...values });
    });
  }

  function showToast(message, kind = "info") {
    const toast = document.createElement("div");
    toast.className = `toast ${kind === "error" ? "error" : kind === "success" ? "success" : ""}`;
    toast.textContent = message;
    elements.toastRegion.appendChild(toast);
    window.setTimeout(() => toast.remove(), 4200);
  }

  function setLoginMessage(message, isError = true) {
    elements.loginMessage.textContent = message ?? "";
    elements.loginMessage.style.color = isError ? "var(--red)" : "var(--green)";
  }

  function applyTheme(theme) {
    state.theme = theme === "dark" ? "dark" : "light";
    document.body.classList.toggle("dark", state.theme === "dark");
    try {
      localStorage.setItem("ticket-alert-theme", state.theme);
    } catch {
      showToast("Não foi possível salvar a preferência de tema.");
    }
  }

  function priorityKey(ticket) {
    const raw = String(ticket.priorityKey ?? ticket.priority ?? "").toLowerCase();
    if (raw === "critical" || raw === "critica" || raw === "crítica" || raw === "0") return "critical";
    if (raw === "high" || raw === "alta" || raw === "1") return "high";
    if (raw === "low" || raw === "baixa" || raw === "4") return "low";
    return "normal";
  }

  function statusKey(ticket) {
    const raw = String(ticket.statusKey ?? ticket.status ?? "").toLowerCase();
    if (raw === "pending" || raw.includes("aguard")) return "pending";
    if (raw === "open" || raw.includes("andamento") || raw.includes("aberto")) return "open";
    return "other";
  }

  function badgeClass(ticket) {
    return `badge-priority-${priorityKey(ticket)}`;
  }

  function statusClass(ticket) {
    const key = statusKey(ticket);
    return key === "open" ? "badge-status-open" : key === "pending" ? "badge-status-pending" : "badge-status-other";
  }

  function visibleTickets() {
    const query = state.search.trim().toLocaleLowerCase("pt-BR");
    return state.tickets.filter(ticket => {
      const textMatch = !query || [
        ticket.id, ticket.title, ticket.description, ticket.requester,
        ticket.operator, ticket.responsible, ticket.statusLabel, ticket.priorityLabel
      ].some(value => String(value ?? "").toLocaleLowerCase("pt-BR").includes(query));
      return textMatch
        && (state.priority === "all" || priorityKey(ticket) === state.priority)
        && (state.status === "all" || statusKey(ticket) === state.status);
    });
  }

  function ticketCard(ticket, index) {
    return `
      <article class="ticket-card" role="button" tabindex="0" data-ticket-id="${Number(ticket.id)}" style="animation-delay:${Math.min(index * 22, 180)}ms">
        <div class="ticket-main">
          <div class="ticket-title-row">
            <span class="ticket-id">#${Number(ticket.id)}</span>
            <h3 class="ticket-title" title="${escapeHtml(ticket.title)}">${escapeHtml(ticket.title)}</h3>
          </div>
          <p class="ticket-description">${escapeHtml(ticket.description || "Sem descrição informada.")}</p>
          <div class="ticket-meta">
            <span class="badge ${statusClass(ticket)}">${escapeHtml(ticket.statusLabel)}</span>
            <span class="badge ${badgeClass(ticket)}">${escapeHtml(ticket.priorityLabel)}</span>
            <span class="ticket-responsible" title="Responsável">${escapeHtml(ticket.responsible || "Sem responsável")}</span>
            <span class="ticket-age">${escapeHtml(ticket.age || "Data não informada")}</span>
          </div>
        </div>
        <span class="ticket-chevron" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="m9 18 6-6-6-6"/></svg></span>
      </article>`;
  }

  function renderTickets() {
    const items = visibleTickets();
    elements.ticketList.innerHTML = items.map(ticketCard).join("");
    elements.emptyState.classList.toggle("hidden", items.length > 0);
    elements.ticketList.classList.toggle("hidden", items.length === 0);
    elements.resultCount.textContent = `${items.length} ${items.length === 1 ? "chamado" : "chamados"}`;
    elements.navTicketCount.textContent = state.tickets.length;
    elements.statusAllCount.textContent = state.tickets.length;
    bindTicketCards();
  }

  function bindTicketCards() {
    elements.ticketList.querySelectorAll("[data-ticket-id]").forEach(card => {
      const open = () => openTicket(Number(card.dataset.ticketId));
      card.addEventListener("click", open);
      card.addEventListener("keydown", event => {
        if (event.key === "Enter" || event.key === " ") {
          event.preventDefault();
          open();
        }
      });
    });
  }

  function renderSummary() {
    const opened = state.tickets.filter(ticket => statusKey(ticket) === "open").length;
    const pendingCount = state.tickets.filter(ticket => statusKey(ticket) === "pending").length;
    const critical = state.tickets.filter(ticket => priorityKey(ticket) === "critical").length;
    elements.metricTotal.textContent = state.tickets.length;
    elements.metricOpen.textContent = opened;
    elements.metricPending.textContent = pendingCount;
    elements.metricCritical.textContent = critical;
    elements.sideOpenCount.textContent = opened;
    elements.sidePendingCount.textContent = pendingCount;
    elements.sideCriticalCount.textContent = critical;
  }

  function renderActivity() {
    const events = state.events.slice(0, 35);
    const unread = state.events.filter(event => event.unread).length;
    elements.activityList.innerHTML = events.map(event => `
      <button class="activity-item ${event.unread ? "unread" : ""}" type="button" data-event-id="${escapeHtml(event.id)}">
        <span class="activity-dot"></span>
        <span class="activity-item-body">
          <span class="activity-meta"><span>#${Number(event.ticketKey)}</span><span>${escapeHtml(event.age)}</span></span>
          <span class="activity-title">${escapeHtml(event.title)}</span>
          <span class="activity-copy">${escapeHtml(event.preview || event.detail || event.to || "Atualização do chamado.")}</span>
          <span class="activity-type">${event.type === "reply" ? "Nova resposta" : "Atualização de status"}</span>
        </span>
      </button>`).join("");
    elements.activityEmpty.classList.toggle("hidden", events.length > 0);
    elements.activityList.classList.toggle("hidden", events.length === 0);
    elements.navUnreadCount.textContent = unread;
    elements.activityFooterText.textContent = unread === 0 ? "Tudo em dia" : `${unread} atualização(ões) não lida(s)`;
    elements.activityList.querySelectorAll("[data-event-id]").forEach(item => {
      item.addEventListener("click", () => {
        const event = state.events.find(candidate => candidate.id === item.dataset.eventId);
        if (event) {
          markTicketRead(event.ticketKey);
          openTicket(event.ticketKey);
        }
      });
    });
    renderNotifications();
  }

  function renderNotifications() {
    const unreadEvents = state.events.filter(event => event.unread).slice(0, 30);
    elements.notificationCount.textContent = unreadEvents.length;
    elements.notificationCount.classList.toggle("zero", unreadEvents.length === 0);
    elements.drawerSubtitle.textContent = unreadEvents.length
      ? `${unreadEvents.length} atualização(ões) não lida(s)`
      : "Atualizações dos seus chamados";
    elements.notificationList.innerHTML = unreadEvents.map(event => `
      <button class="drawer-item unread" type="button" data-ticket-key="${Number(event.ticketKey)}">
        <span class="activity-meta"><span>${event.type === "reply" ? "Nova resposta" : "Mudança no chamado"}</span><span>${escapeHtml(event.age)}</span></span>
        <strong>#${Number(event.ticketKey)} · ${escapeHtml(event.title)}</strong>
        <p>${escapeHtml(event.preview || event.detail || event.to || "Uma atualização requer sua atenção.")}</p>
      </button>`).join("");
    elements.notificationEmpty.classList.toggle("hidden", unreadEvents.length > 0);
    elements.notificationList.classList.toggle("hidden", unreadEvents.length === 0);
    document.getElementById("markAllRead").disabled = unreadEvents.length === 0;
    elements.notificationList.querySelectorAll("[data-ticket-key]").forEach(item => {
      item.addEventListener("click", () => {
        const ticketKey = Number(item.dataset.ticketKey);
        closeNotificationDrawer();
        markTicketRead(ticketKey);
        openTicket(ticketKey);
      });
    });
  }

  function renderDashboard(message) {
    state.tickets = Array.isArray(message.tickets) ? message.tickets : [];
    state.events = Array.isArray(message.events) ? message.events : [];
    state.connected = Boolean(message.connected);
    elements.connectionDot.classList.toggle("offline", !state.connected);
    elements.connectionText.textContent = state.connected ? "Banco de dados conectado" : "Sem conexão com o banco";
    elements.lastSync.textContent = message.lastSync ?? "--:--";
    renderSummary();
    renderTickets();
    renderActivity();
    renderMonitor();
    if (message.error) showToast(message.error, "error");
  }

  function renderMonitor() {
    const unread = state.events.filter(event => event.unread).length;
    elements.monitorConnectionDot.classList.toggle("offline", !state.connected);
    elements.monitorTime.textContent = elements.lastSync.textContent;
    elements.monitorUnreadCount.textContent = unread === 0 ? "Tudo lido" : `${unread} não lida(s)`;
    elements.monitorAllCount.textContent = state.events.length;
    elements.monitorMarkAllRead.disabled = unread === 0;

    const visibleEvents = state.events
      .filter(event => state.monitorFilter === "all" || event.type === state.monitorFilter)
      .slice(0, 30);
    elements.monitorFeed.innerHTML = visibleEvents.map(event => `
      <button class="monitor-item ${event.unread ? "unread" : ""}" type="button" data-monitor-event-id="${escapeHtml(event.id)}">
        <span class="monitor-item-body">
          <span class="monitor-item-topline">
            <span class="monitor-item-id">#${Number(event.ticketKey)}</span>
            <span class="monitor-item-age">${escapeHtml(event.age)}</span>
          </span>
          <strong>${escapeHtml(event.title)}</strong>
          <span class="monitor-item-status ${monitorStatusClass(event)}">
            ${escapeHtml(event.type === "reply" ? "Nova resposta" : event.to || "Atualização de status")}
          </span>
        </span>
        <span class="monitor-item-chevron" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="m9 18 6-6-6-6"/></svg></span>
      </button>`).join("");
    elements.monitorEmpty.classList.toggle("hidden", visibleEvents.length > 0);
    elements.monitorFeed.classList.toggle("hidden", visibleEvents.length === 0);
    elements.monitorFeed.querySelectorAll("[data-monitor-event-id]").forEach(item => {
      item.addEventListener("click", () => {
        const event = state.events.find(candidate => candidate.id === item.dataset.monitorEventId);
        if (!event) return;
        markTicketRead(event.ticketKey);
        openTicket(event.ticketKey);
      });
    });
  }

  function monitorStatusClass(event) {
    if (event.type === "reply") return "reply";
    const status = String(event.to ?? "").toLocaleLowerCase("pt-BR");
    if (status.includes("aguard")) return "pending";
    if (status.includes("andamento") || status.includes("aberto")) return "open";
    return "status";
  }

  async function openTicket(ticketId) {
    let ticket;
    try {
      const result = await request("open-ticket", { ticketKey: Number(ticketId) });
      ticket = result.ticket;
    } catch (error) {
      showToast(error.message, "error");
      return;
    }
    if (!ticket) return;

    elements.ticketDialogTitle.textContent = `#${ticket.id} · ${ticket.title}`;
    const relatedReplies = state.events
      .filter(event => event.type === "reply" && Number(event.ticketKey) === Number(ticket.id))
      .slice(0, 5);
    const replies = relatedReplies.length
      ? `<section><div class="dialog-eyebrow">RESPOSTAS RECENTES</div><div class="related-replies">${relatedReplies.map(reply => `<p class="ticket-description-full"><strong>${escapeHtml(reply.author || "Equipe de suporte")}</strong> · ${escapeHtml(reply.age)}<br>${escapeHtml(reply.detail)}</p>`).join("")}</div></section>`
      : "";
    elements.ticketDialogBody.innerHTML = `
      <div class="ticket-detail-content">
        <div class="ticket-detail-badges">
          <span class="badge ${statusClass(ticket)}">${escapeHtml(ticket.statusLabel)}</span>
          <span class="badge ${badgeClass(ticket)}">${escapeHtml(ticket.priorityLabel)}</span>
        </div>
        <div class="ticket-detail-grid">
          ${detailField("Solicitante", ticket.requester)}
          ${detailField("Responsável", ticket.responsible)}
          ${detailField("Operador", ticket.operator)}
          ${detailField("Aberto em", ticket.openedAt)}
        </div>
        <section><div class="dialog-eyebrow">DESCRIÇÃO</div><p class="ticket-description-full">${escapeHtml(ticket.description || "Sem descrição informada.")}</p></section>
        ${replies}
      </div>`;
    elements.ticketDialog.showModal();
  }

  function detailField(label, value) {
    return `<div class="detail-field"><span>${escapeHtml(label)}</span><strong>${escapeHtml(value || "Não informado")}</strong></div>`;
  }

  function markTicketRead(ticketKey) {
    state.events.forEach(event => {
      if (Number(event.ticketKey) === Number(ticketKey)) event.unread = false;
    });
    renderActivity();
    renderMonitor();
    request("read-ticket", { ticketKey: Number(ticketKey) }).catch(error => showToast(error.message, "error"));
  }

  function markAllRead() {
    state.events.forEach(event => { event.unread = false; });
    renderActivity();
    renderMonitor();
    request("read-all").catch(error => showToast(error.message, "error"));
  }

  function openNotificationDrawer() {
    elements.notificationDrawer.classList.remove("hidden");
    elements.drawerBackdrop.classList.remove("hidden");
  }

  function closeNotificationDrawer() {
    elements.notificationDrawer.classList.add("hidden");
    elements.drawerBackdrop.classList.add("hidden");
  }

  function openSettings() {
    elements.settingsDialog.showModal();
    elements.updateStatus.textContent = `Versão atual ${elements.settingsVersion.textContent}`;
    request("settings-get").then(data => {
      elements.startupToggle.checked = Boolean(data.startupEnabled);
      elements.settingsVersion.textContent = data.version;
      elements.updateStatus.textContent = `Versão atual ${data.version}`;
    }).catch(error => showToast(error.message, "error"));
  }

  function applyUpdateResult(update) {
    state.update = update;
    elements.updateStatus.textContent = update.message || "Consulta concluída.";
    elements.updateNotes.hidden = !update.releaseNotes;
    elements.updateNotes.textContent = update.releaseNotes || "";
    elements.installUpdate.hidden = !update.hasUpdate;
    if (update.hasUpdate) showToast(`A versão ${update.latestVersion} está disponível.`, "success");
  }

  function handleMessage(message) {
    if (message.type === "response") {
      const task = pending.get(message.requestId);
      if (!task) return;
      window.clearTimeout(task.timeout);
      pending.delete(message.requestId);
      if (message.ok) task.resolve(message.data);
      else task.reject(new Error(message.error || "Não foi possível concluir a operação."));
      return;
    }

    if (message.type === "initialize") {
      elements.appVersion.textContent = `v${message.version}`;
      if (message.rememberedUsername) {
        elements.username.value = message.rememberedUsername;
        elements.rememberUser.checked = true;
      }
      if (message.rememberedPassword) {
        elements.password.value = message.rememberedPassword;
        elements.rememberPassword.checked = true;
      }
      if (message.startupError) {
        setLoginMessage(message.startupError);
        elements.loginSubmit.disabled = true;
      }
      if (message.user) setSession(message.user);
      return;
    }

    if (message.type === "session") {
      setSession(message.user);
      return;
    }

    if (message.type === "dashboard") {
      renderDashboard(message);
      return;
    }

    if (message.type === "window-state") {
      const maximized = message.state === "maximized";
      elements.maximizeButton.setAttribute("aria-label", maximized ? "Restaurar" : "Maximizar");
      elements.maximizeButton.title = maximized ? "Restaurar" : "Maximizar";
      if (state.user && typeof message.dashboardOpen === "boolean") {
        state.dashboardOpen = message.dashboardOpen;
        elements.monitorView.classList.toggle("hidden", state.dashboardOpen);
        elements.workspace.classList.toggle("hidden", !state.dashboardOpen);
        elements.maximizeButton.classList.toggle("hidden", !state.dashboardOpen);
      }
      return;
    }

    if (message.type === "ticket-error") showToast(message.message, "error");
  }

  function setSession(user) {
    const wasAuthenticated = Boolean(state.user);
    state.user = user ?? null;
    elements.loginView.classList.toggle("hidden", Boolean(user));
    elements.windowBar.classList.toggle("hidden", Boolean(user) && !state.dashboardOpen);
    elements.monitorView.classList.toggle("hidden", !user || state.dashboardOpen);
    elements.workspace.classList.toggle("hidden", !user || !state.dashboardOpen);
    elements.maximizeButton.classList.toggle("hidden", Boolean(user) && !state.dashboardOpen);
    if (!user) {
      state.dashboardOpen = false;
      elements.monitorView.classList.add("hidden");
      elements.workspace.classList.add("hidden");
      elements.windowBar.classList.remove("hidden");
      elements.maximizeButton.classList.remove("hidden");
      state.tickets = [];
      state.events = [];
      renderDashboard({ tickets: [], events: [], connected: false });
      elements.password.value = "";
      setLoginMessage("");
      return;
    }

    const displayName = user.displayName || user.username || "Usuário";
    elements.sidebarUsername.textContent = displayName;
    elements.sidebarRole.textContent = user.role === "admin" ? "Administrador" : "Usuário";
    elements.userAvatar.textContent = displayName.trim().slice(0, 1).toLocaleUpperCase("pt-BR");
    document.getElementById("pageSubtitle").textContent = user.role === "admin"
      ? "Visão completa dos chamados da equipe."
      : "Acompanhe seus chamados e atualizações.";
    elements.password.value = "";
    setLoginMessage("");
    if (!wasAuthenticated) {
      state.dashboardOpen = false;
      elements.monitorView.classList.remove("hidden");
      elements.workspace.classList.add("hidden");
      elements.windowBar.classList.add("hidden");
      elements.maximizeButton.classList.add("hidden");
      request("monitor-open").catch(error => showToast(error.message, "error"));
    }
  }

  function openDashboard() {
    state.dashboardOpen = true;
    elements.monitorView.classList.add("hidden");
    elements.workspace.classList.remove("hidden");
    elements.windowBar.classList.remove("hidden");
    elements.maximizeButton.classList.remove("hidden");
    request("dashboard-open").catch(error => showToast(error.message, "error"));
  }

  function returnToMonitor() {
    state.dashboardOpen = false;
    elements.workspace.classList.add("hidden");
    elements.monitorView.classList.remove("hidden");
    elements.windowBar.classList.add("hidden");
    elements.maximizeButton.classList.add("hidden");
    request("monitor-open").catch(error => showToast(error.message, "error"));
  }

  function escapeHtml(value) {
    return String(value ?? "").replace(/[&<>"']/g, character => ({
      "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;"
    })[character]);
  }

  elements.loginForm.addEventListener("submit", async event => {
    event.preventDefault();
    const username = elements.username.value.trim();
    const password = elements.password.value;
    if (!username || !password) {
      setLoginMessage("Informe usuário e senha.");
      return;
    }

    elements.loginSubmit.disabled = true;
    elements.loginSubmit.querySelector("span").textContent = "Validando acesso...";
    setLoginMessage("");
    try {
      const result = await request("login", {
        username,
        password,
        rememberUser: elements.rememberUser.checked,
        rememberPassword: elements.rememberPassword.checked
      });
      setSession(result.user);
    } catch (error) {
      setLoginMessage(error.message);
    } finally {
      elements.loginSubmit.disabled = false;
      elements.loginSubmit.querySelector("span").textContent = "Entrar no monitor";
    }
  });

  elements.togglePassword.addEventListener("click", () => {
    const visible = elements.password.type === "password";
    elements.password.type = visible ? "text" : "password";
    elements.togglePassword.setAttribute("aria-label", visible ? "Ocultar senha" : "Mostrar senha");
  });

  document.getElementById("refreshButton").addEventListener("click", () => {
    request("refresh").catch(error => showToast(error.message, "error"));
  });
  document.getElementById("monitorRefreshButton").addEventListener("click", () => {
    request("refresh").catch(error => showToast(error.message, "error"));
  });
  document.getElementById("monitorDashboardButton").addEventListener("click", openDashboard);
  document.getElementById("returnToMonitorButton").addEventListener("click", returnToMonitor);
  document.getElementById("monitorFilters").addEventListener("click", event => {
    const button = event.target.closest("[data-monitor-filter]");
    if (!button) return;
    state.monitorFilter = button.dataset.monitorFilter;
    document.querySelectorAll("[data-monitor-filter]").forEach(tab => {
      const selected = tab === button;
      tab.classList.toggle("selected", selected);
      tab.setAttribute("aria-selected", String(selected));
    });
    renderMonitor();
  });
  elements.monitorMarkAllRead.addEventListener("click", markAllRead);
  document.getElementById("monitorMinimizeButton").addEventListener("click", () => {
    request("window-minimize").catch(error => showToast(error.message, "error"));
  });
  document.getElementById("emptyRefreshButton").addEventListener("click", () => {
    request("refresh").catch(error => showToast(error.message, "error"));
  });
  elements.searchInput.addEventListener("input", () => {
    state.search = elements.searchInput.value;
    elements.clearSearch.hidden = !state.search;
    renderTickets();
  });
  elements.clearSearch.addEventListener("click", () => {
    elements.searchInput.value = "";
    state.search = "";
    elements.clearSearch.hidden = true;
    renderTickets();
    elements.searchInput.focus();
  });
  document.getElementById("priorityFilters").addEventListener("click", event => {
    const button = event.target.closest("[data-priority]");
    if (!button) return;
    state.priority = button.dataset.priority;
    document.querySelectorAll("[data-priority]").forEach(chip => chip.classList.toggle("selected", chip === button));
    renderTickets();
  });
  document.getElementById("statusFilters").addEventListener("click", event => {
    const button = event.target.closest("[data-status]");
    if (!button) return;
    state.status = button.dataset.status;
    document.querySelectorAll("[data-status]").forEach(tab => tab.classList.toggle("selected", tab === button));
    renderTickets();
  });
  document.getElementById("notificationButton").addEventListener("click", openNotificationDrawer);
  document.getElementById("closeNotifications").addEventListener("click", closeNotificationDrawer);
  elements.drawerBackdrop.addEventListener("click", closeNotificationDrawer);
  document.getElementById("markAllRead").addEventListener("click", markAllRead);
  document.getElementById("drawerMarkAll").addEventListener("click", markAllRead);
  document.getElementById("settingsButton").addEventListener("click", openSettings);
  document.getElementById("settingsThemeButton").addEventListener("click", () => applyTheme(state.theme === "dark" ? "light" : "dark"));
  document.getElementById("themeButton").addEventListener("click", () => applyTheme(state.theme === "dark" ? "light" : "dark"));
  document.getElementById("logoutButton").addEventListener("click", () => {
    request("logout").catch(error => showToast(error.message, "error"));
  });
  elements.startupToggle.addEventListener("change", async () => {
    const enabled = elements.startupToggle.checked;
    elements.startupToggle.disabled = true;
    try {
      const result = await request("startup-set", { enabled });
      elements.startupToggle.checked = Boolean(result.enabled);
      showToast(result.enabled ? "Inicialização automática ativada." : "Inicialização automática desativada.", "success");
    } catch (error) {
      elements.startupToggle.checked = !enabled;
      showToast(error.message, "error");
    } finally {
      elements.startupToggle.disabled = false;
    }
  });
  document.getElementById("checkUpdates").addEventListener("click", async event => {
    const button = event.currentTarget;
    button.disabled = true;
    button.textContent = "Verificando...";
    try {
      applyUpdateResult(await request("update-check"));
    } catch (error) {
      elements.updateStatus.textContent = error.message;
    } finally {
      button.disabled = false;
      button.textContent = "Verificar novamente";
    }
  });
  elements.installUpdate.addEventListener("click", async () => {
    elements.installUpdate.disabled = true;
    elements.installUpdate.textContent = "Preparando instalador...";
    try {
      await request("update-install");
    } catch (error) {
      showToast(error.message, "error");
      elements.installUpdate.disabled = false;
      elements.installUpdate.textContent = "Baixar e instalar";
    }
  });
  document.getElementById("exitButton").addEventListener("click", () => {
    request("exit").catch(error => showToast(error.message, "error"));
  });

  document.querySelectorAll("[data-close-dialog]").forEach(button => {
    button.addEventListener("click", () => button.closest("dialog")?.close());
  });
  document.querySelectorAll("dialog").forEach(dialog => {
    dialog.addEventListener("click", event => {
      if (event.target === dialog) dialog.close();
    });
  });

  document.querySelectorAll("[data-window]").forEach(button => {
    button.addEventListener("click", () => {
      const action = button.dataset.window;
      const type = action === "minimize" ? "window-minimize" : action === "maximize" ? "window-maximize" : "window-close";
      request(type).catch(error => showToast(error.message, "error"));
    });
  });
  const titleBar = document.querySelector(".window-bar");
  titleBar.addEventListener("pointerdown", event => {
    if (event.button === 0 && !event.target.closest("button")) {
      request("window-drag").catch(error => showToast(error.message, "error"));
    }
  });
  titleBar.addEventListener("dblclick", event => {
    if (!event.target.closest("button")) {
      request("window-maximize").catch(error => showToast(error.message, "error"));
    }
  });
  elements.monitorHeading.addEventListener("pointerdown", event => {
    if (event.button === 0 && !event.target.closest("button")) {
      request("window-drag").catch(error => showToast(error.message, "error"));
    }
  });

  document.querySelectorAll("[data-view]").forEach(button => {
    button.addEventListener("click", () => {
      document.querySelectorAll("[data-view]").forEach(item => item.classList.toggle("active", item === button));
      if (button.dataset.view === "activity") openNotificationDrawer();
      else document.getElementById("ticketsView").scrollIntoView({ behavior: "smooth" });
    });
  });

  try {
    applyTheme(localStorage.getItem("ticket-alert-theme") || "light");
  } catch {
    applyTheme("light");
  }

  if (host) {
    host.addEventListener("message", event => handleMessage(event.data));
    request("ready").catch(error => setLoginMessage(error.message));
  } else {
    setLoginMessage("Abra esta interface pelo IT Support Monitor.", true);
    elements.loginSubmit.disabled = true;
  }
})();
