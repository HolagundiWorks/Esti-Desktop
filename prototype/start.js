"use strict";

const companyFields = [
  ["name", "Company or department", true], ["address", "Office address"], ["email", "Email", false, "email"],
  ["phone", "Phone", false, "tel"]
];
const clientFields = [
  ["name", "Client or organisation", true], ["contact", "Contact person"], ["email", "Email", false, "email"],
  ["phone", "Phone", false, "tel"], ["address", "Postal address"], ["reference", "Client reference"]
];
const contractorFields = [...clientFields.map(([key, label, ...options]) =>
  [key, key === "name" ? "Contractor or company" : key === "reference" ? "Contractor reference" : label, ...options]),
  ["registration", "Registration or licence"]];

function loadDirectory(key, fallback) {
  try { return JSON.parse(localStorage.getItem(key)) ?? fallback; }
  catch { return fallback; }
}

const directory = {
  company: loadDirectory("esti-prototype-company", { name: sampleProject.firm, engineer: sampleProject.engineer }),
  clients: loadDirectory("esti-prototype-clients", [{ name: sampleProject.client, contact: "Project office", address: "New Delhi" }]),
  contractors: loadDirectory("esti-prototype-contractors", [{ name: "Sample Civil Works", contact: "Site office" }])
};
const start = byId("start");
const preparingEngineers = () => directory.company.engineers ??
  (directory.company.engineer ? [directory.company.engineer] : []);
const buttonMarkup = (label, action, secondary = false) =>
  `<button type="button" data-start-action="${action}" ${secondary ? 'class="secondary"' : ""}>${label}</button>`;

function persistDirectory(key) {
  try {
    localStorage.setItem(`esti-prototype-${key}`, JSON.stringify(directory[key]));
    return "Saved in this browser.";
  } catch { return "Saved for this session. Browser storage is unavailable."; }
}

function launchProject() {
  byId("rate-sidebar").hidden = true;
  byId("start-nav").querySelectorAll("button").forEach(button => button.removeAttribute("aria-current"));
  byId("workflow-project").hidden = false;
  byId("workflow").hidden = false;
  start.hidden = true;
  byId("main").hidden = false;
  show(active);
}

function editDirectory(key, index = -1) {
  const editingCompany = key === "company";
  const singular = key === "contractors" ? "contractor" : "client";
  const fields = editingCompany ? companyFields : key === "contractors" ? contractorFields : clientFields;
  const record = editingCompany ? directory.company : directory[key][index] || {};
  start.insertAdjacentHTML("beforeend", panel(editingCompany ? "Company profile" : `${index < 0 ? "New" : "Edit"} ${singular}`, `
    <form id="directory-form">
      <div class="fields">${fields.map(([name, label, required, type = "text"]) =>
        `<label>${label}${required ? " (required)" : ""}<input name="${name}" type="${type}" ${required ? "required" : ""}></label>`).join("")}</div>
      ${editingCompany ? '<label>Preparing engineers (one name per line)<textarea name="engineers" rows="4"></textarea></label>' : ""}
      <div class="start-actions"><button type="submit">${editingCompany ? "Save settings" : `Save ${singular}`}</button>
      ${buttonMarkup("Cancel", `cancel:${key}`, true)}</div>
    </form>`));
  const form = byId("directory-form");
  fields.forEach(([name]) => { form.elements.namedItem(name).value = record[name] || ""; });
  if (editingCompany) form.elements.namedItem("engineers").value = preparingEngineers().join("\n");
  form.addEventListener("submit", event => {
    event.preventDefault();
    const values = Object.fromEntries([...new FormData(form)].map(([name, value]) => [name, value.trim()]));
    if (!values.name) {
      form.elements.namedItem("name").focus();
      byId("start-status").textContent = "Enter a name.";
      return;
    }
    if (editingCompany) {
      values.engineers = [...new Map(values.engineers.split(/\r?\n/).map(name => name.trim())
        .filter(Boolean).map(name => [name.toLowerCase(), name])).values()];
      directory.company = { ...directory.company, ...values };
    }
    else if (index < 0) directory[key].push(values);
    else directory[key][index] = values;
    showStart(key, persistDirectory(key));
  });
  form.elements.namedItem("name").focus();
}

function showStart(page, message = "", focus = true, editCompany = false) {
  editingProject = false;
  byId("main").hidden = true;
  byId("workflow-project").hidden = true;
  byId("workflow").hidden = true;
  byId("rate-sidebar").hidden = page !== "rates";
  start.hidden = false;
  byId("start-nav").querySelectorAll("button").forEach(button => {
    if (button.dataset.start === page) button.setAttribute("aria-current", "page");
    else button.removeAttribute("aria-current");
  });
  const titles = { projects: "Projects", company: "Company settings", clients: "Clients", contractors: "Contractors", rates: "RateCard" };
  start.innerHTML = `<h1 id="start-title" tabindex="-1">${titles[page]}</h1><p id="start-status" class="start-status" role="status"></p>`;
  byId("start-status").textContent = message;
  if (page === "projects") {
    start.insertAdjacentHTML("beforeend", `<div class="start-content">${panel("Select a project", `
      <p>Open the sample project to review its estimate and billing workflow.</p>
      ${table(["Project number", "Project name", "Site", "Action"], [["", "", "", buttonMarkup("Open project", "open")]])}`)}</div>`);
    const cells = start.querySelector("tbody tr").cells;
    ["number", "name", "site"].forEach((key, index) => { cells[index].textContent = project[key] || "—"; });
  } else if (page === "company") {
    if (editCompany) editDirectory("company");
    else {
      start.insertAdjacentHTML("beforeend", `<div class="start-content">${panel("Company profile", `
        <dl class="fields company-values"></dl>
        <div class="start-actions">${buttonMarkup("Edit company settings", "edit-company")}</div>`)}</div>`);
      const details = start.querySelector("dl");
      [...companyFields, ["engineers", "Preparing engineers"]].forEach(([key, label]) => {
        const group = document.createElement("div");
        const term = document.createElement("dt");
        const value = document.createElement("dd");
        term.textContent = label;
        value.textContent = (key === "engineers" ? preparingEngineers().join("\n") : directory.company[key]) || "—";
        group.append(term, value);
        details.append(group);
      });
    }
  } else if (page === "rates") {
    showRateCard(start);
  } else {
    const singular = page === "contractors" ? "contractor" : "client";
    start.insertAdjacentHTML("beforeend", `<div class="start-actions">${buttonMarkup(`New ${singular}`, `new:${page}`)}</div>
      <div class="start-content">${table([page === "contractors" ? "Contractor" : "Client", "Contact", "Email", "Phone", "Action"], [])}</div>`);
    const body = start.querySelector("tbody");
    directory[page].forEach((client, index) => {
      const row = body.insertRow();
      ["name", "contact", "email", "phone"].forEach(key => { row.insertCell().textContent = client[key] || "—"; });
      row.insertCell().innerHTML = buttonMarkup(`Edit ${singular}`, `edit:${page}:${index}`, true);
    });
  }
  if (focus) byId("start-title").focus();
}

byId("start-nav").addEventListener("click", event => {
  const page = event.target.closest("[data-start]")?.dataset.start;
  if (page) showStart(page);
});

start.addEventListener("click", event => {
  const action = event.target.closest("[data-start-action]")?.dataset.startAction;
  if (action === "open") launchProject();
  if (action === "edit-company") showStart("company", "", false, true);
  const [command, page, index] = (action || "").split(":");
  if (command === "cancel") showStart(page);
  if (command === "new" || command === "edit") {
    showStart(page, "", false);
    editDirectory(page, command === "new" ? -1 : Number(index));
  }
});

showStart("projects", "", false);
