"use strict";

const money = new Intl.NumberFormat("en-IN", { style: "currency", currency: "INR" });
const rs = value => money.format(value);
const panel = (title, content) => `<section class="panel"><h2>${title}</h2>${content}</section>`;
const table = (headers, rows) => `<div class="table-scroll" tabindex="0" role="region" aria-label="${headers[0]} table"><table>
  <thead><tr>${headers.map(value => `<th scope="col">${value}</th>`).join("")}</tr></thead>
  <tbody>${rows.map(row => `<tr>${row.map(value => `<td>${value}</td>`).join("")}</tr>`).join("")}</tbody>
</table></div>`;
const field = (key, label) => `<label>${label}<input data-field="${key}"></label>`;
const sampleProject = {
  name: "Community centre repairs", number: "ESTI-DEMO-01", site: "Community centre, New Delhi",
  scope: "Wall finish repairs to the main hall", client: "Sample Municipal Office",
  firm: "Sample Engineering Office", engineer: "A. Sharma", checker: "R. Patel", contractor: ""
};
let project = { ...sampleProject };
try { project = { ...sampleProject, ...JSON.parse(localStorage.getItem("esti-prototype-project") || "{}") }; }
catch { /* Use sample details when browser storage is unavailable. */ }
const projectGroups = [
  ["Work details", [["name", "Project name"], ["number", "Project number"], ["site", "Site"], ["scope", "Scope"]]],
  ["Project parties", [["client", "Client"], ["contractor", "Contractor"], ["engineer", "Prepared by"], ["checker", "Checked by"]]]
];
const projectSelectKeys = ["client", "contractor", "engineer", "checker"];
let editingProject = false;

function renderProjectDetails() {
  const groups = projectGroups.map(([title, fields]) => panel(title, editingProject
    ? `<div class="fields">${fields.map(([key, label]) => projectSelectKeys.includes(key)
      ? `<label>${label}<select data-field="${key}"></select></label>` : field(key, label)).join("")}</div>`
    : `<dl class="fields company-values">${fields.map(([key, label]) =>
      `<div><dt>${label}</dt><dd data-project-value="${key}"></dd></div>`).join("")}</dl>`)).join("");
  const actions = editingProject
    ? '<button type="submit">Save project</button><button type="button" class="secondary" id="cancel-project-edit">Cancel</button>'
    : '<button type="button" id="edit-project">Edit project details</button>';
  return `<form id="project-details-form">${groups}<div class="start-actions">${actions}</div></form>`;
}
const phases = [
  {
    name: "Project", title: "Project setup",
    description: "Capture work details, the client and the people responsible for the estimate.",
    test: "Save and reopen an existing project, then issue an estimate and verify that its cover retains the preparer recorded at issue.",
    render: renderProjectDetails
  },
  {
    name: "Estimates", title: "Detailed estimate",
    description: "Record proposed measurements, review the rate source, and issue the estimate abstract.",
    metrics: [["Proposed quantity", "34 m²"], ["Estimate rate", rs(70) + "/m²"], ["Estimated amount", rs(2380)]],
    test: "Enter 12 × 3 m and deduct a 2 × 1 m opening. Verify that 34 m² prices at ₹2,380 and the detailed sheet ties to the abstract.",
    render: () => panel("Proposed measurements", table(["Work code", "Location", "Measurement", "Quantity"], [
      ["1.1", "Main hall wall", "12 m × 3 m", "36 m²"], ["1.1", "Opening deduction", "2 m × 1 m", "−2 m²"]
    ])) + panel("Pricing and abstract", table(["Work code", "Billing quantity", "Basis", "Rate", "Amount"], [
      ["1.1", "34 m²", `${defaultRateVersion} · Works1 · example`, rs(70), rs(2380)]
    ]) + "<details><summary>Rate analysis and source</summary><p>The worked estimate uses the bundled Works1 item 1.1 rate. A non-schedule line would show materials, labour, plant and approved adjustments here.</p></details>")
  },
  {
    name: "Agreement", title: "Agreement schedule",
    description: "Select a contractor and base rate version, assemble the work schedule, then freeze the accepted rates.",
    test: "Create a draft from 2026-27-Q1, change one work rate, and freeze it as 2026-27-Q1-A. Check that the base rates and another contractor's schedule remain independent.",
    render: () => '<div id="agreement-schedule"></div>'
  },
  {
    name: "Measurement book", title: "Measurement book",
    description: "Record executed work, check the evidence, and certify quantities for billing.",
    metrics: [["Certified quantity", "34 m²"], ["Certified entries", "3"]],
    test: "Record and certify 20, 12 and 2 m² against the agreement. Verify a correction preserves the original entry and only certified quantities flow to billing.",
    render: () => panel("Work done · AGR-01", table(["MB entry", "Work code", "Location", "Measured", "Certified", "Status"], [
      ["MB-01 / p. 1", "1.1", "Main hall north wall", "20 m²", "20 m²", "Certified"],
      ["MB-01 / p. 2", "1.1", "Main hall south wall", "12 m²", "12 m²", "Certified"],
      ["MB-01 / p. 3", "1.1", "Main hall returns", "2 m²", "2 m²", "Certified"]
    ]) + "<details><summary>MB-01 evidence</summary><p>Sample recorder, checker, contractor acknowledgement and site evidence references belong to each entry.</p></details>")
  },
  {
    name: "Reconciliation", title: "Reconciliation",
    description: "Compare contract quantities, certified work and prior billing at the final bill cut-off.",
    metrics: [["Certified", "34 m²"], ["Previously billed", "32 m²"], ["Eligible this bill", "2 m²"]],
    test: "Verify the final bill receives only 2 m² and the five-unit material variance remains a separate review item.",
    render: () => panel("Agreement quantities", table(["Work code", "Agreement", "Approved variation", "Certified", "Prior billed", "Eligible"], [
      ["1.1", "34 m²", "0 m²", "34 m²", "32 m²", "2 m²"]
    ])) + panel("Material reconciliation", table(["Material", "Accounted", "Theoretical", "Variance", "Disposition"], [
      ["Sample material", "90 units", "85 units", "+5 units", "Review pending"]
    ]))
  },
  {
    name: "Bills and reports", title: "Bills and reports",
    description: "Review running and final bills, adjustments and the measurement evidence behind each amount.",
    metrics: [["Cumulative gross", rs(2210)], ["Cumulative net certified", rs(2185)], ["Final net certified", rs(210)]],
    test: "Verify RA 1, RA 2 and final net values of ₹1,300, ₹675 and ₹210. Check that issuing twice cannot claim the same certified measurement.",
    render: () => panel("Certification register", table(["Bill", "MB page", "This period", "Gross", "Adjustments", "Net certified"], [
      ["RA 1", "1", "20 m²", rs(1300), rs(0), rs(1300)],
      ["RA 2", "2", "12 m²", rs(780), "−₹80 retention · −₹25 recovery", rs(675)],
      ["Final", "3", "2 m²", rs(130), "+₹80 retention release", rs(210)]
    ]) + "<details><summary>Final bill report sections</summary><p>Agreement details, measurement references, previous/current/cumulative work, recoveries and releases, certification and completion evidence.</p></details>")
  }
];
const sampleBillingNotice = "This screen shows the worked billing example. It uses its own sample agreement and measurements.";

const byId = id => document.getElementById(id);
let active = 0;
let notes = {};
try {
  notes = JSON.parse(localStorage.getItem("esti-workflow-review") || "{}") || {};
} catch { /* The download works even when browser storage is unavailable. */ }

function updateProjectContext() {
  byId("workflow-project-name").textContent = project.name;
  byId("workflow-project-number").textContent = project.number;
  byId("context").textContent = `${project.number} / ${project.name} / Phase ${active + 1} of ${phases.length}`;
}

function show(index, moveFocus = true) {
  if (index !== active) editingProject = false;
  active = index;
  const phase = phases[index];
  byId("workflow").querySelectorAll("button").forEach((button, position) => {
    if (position === index) button.setAttribute("aria-current", "step");
    else button.removeAttribute("aria-current");
  });
  updateProjectContext();
  byId("title").textContent = phase.title;
  byId("description").textContent = index >= 3 ? `${phase.description} ${sampleBillingNotice}` : phase.description;
  byId("metrics").innerHTML = (phase.metrics || []).map(([label, value]) => `<div><span>${label}</span><strong>${value}</strong></div>`).join("");
  byId("workspace").innerHTML = phase.render();
  if (index === 0) bindProjectDetails();
  if (byId("agreement-schedule")) showAgreement();
  byId("test").textContent = phase.test;
  byId("feedback").value = notes[index] || "";
  if (moveFocus) byId("title").focus();
}

function bindProjectDetails() {
  const form = byId("project-details-form");
  if (!editingProject) {
    form.querySelectorAll("[data-project-value]").forEach(value => {
      value.textContent = project[value.dataset.projectValue] || "—";
    });
    byId("edit-project").addEventListener("click", () => {
      editingProject = true;
      show(0, false);
      byId("project-details-form").querySelector("input").focus();
    });
    return;
  }
  const inputs = [...form.querySelectorAll("[data-field]")];
  const engineers = preparingEngineers();
  const options = {
    client: directory.clients.map(record => record.name),
    contractor: directory.contractors.map(record => record.name),
    engineer: engineers,
    checker: engineers
  };
  inputs.forEach(input => {
    const key = input.dataset.field;
    const saved = project[key] || "";
    if (input instanceof HTMLSelectElement) {
      const names = [...new Set(options[key])];
      input.add(new Option("Select…", ""));
      names.forEach(name => input.add(new Option(name, name)));
      if (saved && !names.includes(saved)) input.add(new Option(`${saved} (saved selection)`, saved));
    }
    input.value = saved;
    if (input.dataset.field === "name") input.required = true;
    input.addEventListener("input", () => input.setCustomValidity(""));
  });
  const finish = () => {
    editingProject = false;
    show(0, false);
    byId("edit-project").focus();
  };
  byId("cancel-project-edit").addEventListener("click", finish);
  form.addEventListener("submit", event => {
    event.preventDefault();
    const name = inputs.find(input => input.dataset.field === "name");
    if (!name.value.trim()) {
      name.setCustomValidity("Enter a project name.");
      name.reportValidity();
      return;
    }
    project = Object.fromEntries(inputs.map(input => [input.dataset.field, input.value.trim()]));
    try { localStorage.setItem("esti-prototype-project", JSON.stringify(project)); }
    catch { /* Keep the saved details for the current session. */ }
    finish();
  });
}

phases.forEach((phase, index) => {
  const button = document.createElement("button");
  button.type = "button";
  button.textContent = `${index + 1}. ${phase.name}`;
  button.addEventListener("click", () => show(index));
  byId("workflow").append(button);
});
byId("feedback").addEventListener("input", event => {
  notes[active] = event.target.value;
  try { localStorage.setItem("esti-workflow-review", JSON.stringify(notes)); }
  catch { /* Keep notes in memory until downloaded. */ }
});
byId("download").addEventListener("click", () => {
  const text = phases.map((phase, index) => `## ${index + 1}. ${phase.name}\n\n${notes[index] || "(No notes)"}`).join("\n\n");
  const url = URL.createObjectURL(new Blob([`# ESTI workflow review\n\n${text}\n`], { type: "text/markdown" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = "esti-workflow-review.md";
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
});
show(0, false);
