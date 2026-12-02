"use strict";

const agreementStorage = "esti-prototype-agreements";
const projectAgreementKey = sampleProject.number;
const schedules = loadDirectory(agreementStorage, {});
let agreementContractor;

function frozenAgreementVersions() {
  return Object.entries(schedules[projectAgreementKey] || {})
    .filter(([, schedule]) => schedule.frozen)
    .map(([contractor, schedule]) => ({ ...schedule, contractor }));
}

const agreementSuffix = index => {
  let label = "";
  for (let value = index + 1; value > 0; value = Math.floor((value - 1) / 26)) {
    label = String.fromCharCode(65 + (value - 1) % 26) + label;
  }
  return label;
};

function showAgreement(message = "") {
  const root = byId("agreement-schedule");
  const projectSchedules = schedules[projectAgreementKey] || {};
  const contractors = [...new Set([...directory.contractors.map(record => record.name), ...Object.keys(projectSchedules)])];
  agreementContractor ??= project.contractor || "";
  const record = Object.hasOwn(projectSchedules, agreementContractor) ? projectSchedules[agreementContractor] : null;
  const versions = mainRateVersionNames();
  const base = record?.base ?? versions.at(-1) ?? "";
  root.innerHTML = panel("Contractor agreement", `
    <div class="fields">
      <label>Contractor<select id="agreement-contractor"></select></label>
      <label>Base rate version<select id="agreement-base" ${record?.frozen ? "disabled" : ""}></select></label>
    </div>
    <p id="agreement-status" role="status"></p>
    <div id="agreement-work"></div>`);
  const contractor = byId("agreement-contractor");
  contractor.add(new Option("Select contractor", ""));
  contractors.forEach(name => contractor.add(new Option(name, name)));
  if (agreementContractor && !contractors.includes(agreementContractor)) contractor.add(new Option(agreementContractor, agreementContractor));
  contractor.value = agreementContractor;
  contractor.addEventListener("change", () => {
    agreementContractor = contractor.value;
    showAgreement();
    byId("agreement-contractor").focus();
  });
  const basePicker = byId("agreement-base");
  basePicker.add(new Option("Select main rate version", ""));
  versions.forEach(version => basePicker.add(new Option(version, version)));
  if (base && !versions.includes(base)) basePicker.add(new Option(base, base));
  basePicker.value = base;
  const status = byId("agreement-status");
  const work = byId("agreement-work");
  status.textContent = message || (record?.frozen ? `Frozen agreement rate version ${record.version}`
    : record ? "Draft agreement" : "Select a contractor and main rate version.");

  function store(updated) {
    const next = { ...schedules, [projectAgreementKey]: { ...projectSchedules, [agreementContractor]: updated } };
    try { localStorage.setItem(agreementStorage, JSON.stringify(next)); }
    catch { status.textContent = "The browser could not save this agreement."; return false; }
    schedules[projectAgreementKey] = next[projectAgreementKey];
    return true;
  }

  if (!record) {
    work.innerHTML = '<div class="start-actions"><button type="button" id="agreement-start">Create draft schedule</button></div>';
    const create = byId("agreement-start");
    const update = () => { create.disabled = !contractor.value || !basePicker.value; };
    basePicker.addEventListener("change", update);
    update();
    create.addEventListener("click", () => {
      if (store({ base: basePicker.value, lines: [], frozen: false })) showAgreement();
    });
    return;
  }

  const catalogue = version => versionRows("Works", version);
  basePicker.addEventListener("change", () => {
    if (!basePicker.value) { basePicker.value = base; return; }
    const rows = catalogue(basePicker.value);
    const updated = { ...record, base: basePicker.value, lines: record.lines.map(line =>
      ({ ...line, baseRate: agreementBaseRate(rows[line.index]) })) };
    if (store(updated)) showAgreement("Base version updated. Item overrides were retained.");
    else basePicker.value = base;
  });

  const formMarkup = record.frozen ? "" : `
    <div class="fields">
      <label>Work category<select id="agreement-chapter"></select></label>
      <label>Find work by code or specification<input type="search" id="agreement-search"></label>
      <label>Matching work items<select id="agreement-item"></select></label>
    </div>
    <div class="start-actions"><button type="button" id="agreement-add">Add work item</button></div>`;
  const columns = ["Work code", "Specification", "Unit", "Base rate (INR)", "Agreement rate (INR)", "Source"];
  if (!record.frozen) columns.push("Action");
  work.innerHTML = `${formMarkup}<form id="agreement-lines">${table(columns, [])}
    ${record.frozen ? "" : '<div class="start-actions"><button type="submit" class="secondary">Save draft rates</button><button type="submit" name="freeze" id="agreement-freeze">Freeze agreement</button></div>'}</form>`;
  const body = work.querySelector("tbody");
  record.lines.forEach((line, index) => {
    const tr = body.insertRow();
    [line.code, line.specification, line.unit, line.baseRate || "—", line.override || line.baseRate || "—", line.source]
      .forEach(value => { tr.insertCell().textContent = value || "—"; });
    tr.cells[1].replaceChildren();
    renderWorkSpecification(tr.cells[1], line.parentSpecifications || [], line.specification);
    if (record.frozen) return;
    const input = document.createElement("input");
    input.type = "text";
    input.inputMode = "decimal";
    input.setAttribute("aria-label", `Rate override for ${line.code}`);
    input.dataset.line = index;
    input.placeholder = line.baseRate || "Enter rate";
    input.value = line.override;
    tr.cells[4].replaceChildren(input);
    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "secondary";
    remove.textContent = "Remove";
    remove.addEventListener("click", () => {
      const lines = collectDraftRates();
      if (!lines) return;
      lines.splice(index, 1);
      if (store({ ...record, lines })) showAgreement();
    });
    tr.insertCell().append(remove);
  });
  if (record.frozen) return;

  function collectDraftRates() {
    const inputs = [...body.querySelectorAll("input[data-line]")];
    const invalid = inputs.find(input => input.value.trim() && !decimalRate.test(input.value.trim()));
    if (invalid) {
      status.textContent = "Enter a nonnegative decimal rate, or leave the override blank to use the base rate.";
      invalid.focus();
      return null;
    }
    return record.lines.map((line, index) => ({ ...line, override: inputs[index].value.trim() }));
  }

  const source = catalogue(base);
  const search = byId("agreement-search");
  const chapter = byId("agreement-chapter");
  populateWorkChapters(chapter);
  const picker = byId("agreement-item");
  const add = byId("agreement-add");
  const renderMatches = () => {
    const query = search.value.trim().toLowerCase();
    const included = new Set(record.lines.map(line => line.index));
    const matches = source.map((row, index) => ({ row, index })).filter(({ row, index }) =>
      row.row_type === "item" && row.item_code && row.unit && !included.has(index)
      && (!chapter.value || workChapterByIndex[index] === chapter.value)
      && [`${row.item_code} ${row.description}`, ...workParentsByIndex[index]]
        .some(text => text.toLowerCase().includes(query))).slice(0, 30);
    picker.replaceChildren(...matches.map(({ row, index }) =>
      new Option(`${row.item_code} · ${row.description.substring(0, 95)}`, String(index))));
    add.disabled = !matches.length;
  };
  search.addEventListener("input", renderMatches);
  chapter.addEventListener("change", renderMatches);
  renderMatches();
  add.addEventListener("click", () => {
    const lines = collectDraftRates();
    if (!lines || picker.selectedIndex < 0) return;
    const index = Number(picker.value);
    const item = source[index];
    lines.push({ index, code: item.item_code, specification: item.description, parentSpecifications: workParentsByIndex[index], unit: item.unit,
      baseRate: agreementBaseRate(item), override: "", source: `${item.source_file} · p. ${item.source_page}` });
    if (store({ ...record, lines })) showAgreement();
  });
  byId("agreement-freeze").disabled = record.lines.length === 0;
  byId("agreement-lines").addEventListener("submit", event => {
    event.preventDefault();
    const lines = collectDraftRates();
    if (!lines) return;
    const freeze = event.submitter?.id === "agreement-freeze";
    if (freeze && (!lines.length || lines.some(line => !(line.override || line.baseRate)))) {
      status.textContent = "Enter a rate for every work item before freezing.";
      return;
    }
    const used = new Set(Object.values(projectSchedules).map(schedule => schedule.version));
    let serial = 0;
    while (used.has(`${base}-${agreementSuffix(serial)}`)) serial++;
    const version = freeze ? `${base}-${agreementSuffix(serial)}` : undefined;
    if (store({ ...record, lines, frozen: freeze, version })) showAgreement(freeze ? "" : "Draft rates saved.");
  });
}

function agreementBaseRate(item) {
  return editableRate(item?.rate_inr);
}

