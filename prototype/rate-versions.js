"use strict";

const defaultRateVersion = "2026-27-Q1";
const rateStorageKey = "esti-prototype-rate-versions";
const rateVersions = new Map();
try {
  Object.entries(JSON.parse(localStorage.getItem(rateStorageKey) || "{}"))
    .forEach(([name, changes]) => rateVersions.set(name, changes));
} catch { /* The bundled version is available without browser storage. */ }
let selectedRateVersion = defaultRateVersion;

function mainRateVersionNames() {
  return [...new Set([defaultRateVersion, ...rateVersions.keys()])].filter(isQuarterRateVersion).sort();
}

const rateFields = {
  Materials: ["market_rate_inr"],
  Works: ["rate_inr"],
  Labour: [1, 2, 3].flatMap(zone => ["basic", "da", "total"].map(part => `zone_${zone}_${part}`)),
  "Hire charges": ["operating_cost_inr"]
};
const decimalRate = /^\d+(?:\.\d+)?$/;
const rateValue = value => (value || "").trim().replace(/,/g, "");
const editableRate = value => decimalRate.test(rateValue(value)) ? rateValue(value) : "";
const rateEntries = Object.entries(rateCardData).flatMap(([category, rows]) => rows.map((row, index) => ({
  key: `${category}:${index + 1}`, category, row
})));
const rateEntryByKey = new Map(rateEntries.map(entry => [entry.key, entry]));
const editableFields = Object.values(rateFields).flat();
const csvHeaders = ["row_id", "category", "code", "description", "unit", "source_file", ...editableFields];
function getRateChanges(version) {
  const agreement = frozenAgreementVersions().find(schedule => schedule.version === version);
  if (!agreement) return rateVersions.get(version) || {};
  const base = rateVersions.get(agreement.base) || {};
  const changes = { ...base };
  agreement.lines.forEach(line => {
    changes[`Works:${line.index + 1}`] = { rate_inr: line.override || line.baseRate };
  });
  return changes;
}

function versionRows(category, version = selectedRateVersion) {
  const changes = getRateChanges(version);
  return rateCardData[category].map((row, index) => ({ ...row, ...changes[`${category}:${index + 1}`] }));
}

function renderVersionOptions() {
  const picker = byId("rate-version");
  const main = document.createElement("optgroup");
  main.label = "Main rate versions";
  main.append(...mainRateVersionNames().map(name => new Option(name, name)));
  picker.replaceChildren(main);
  const agreements = frozenAgreementVersions();
  if (agreements.length) {
    const derived = document.createElement("optgroup");
    derived.label = "Frozen project agreements";
    derived.append(...agreements.sort((a, b) => a.version.localeCompare(b.version)).map(schedule =>
      new Option(`${schedule.version} · ${schedule.contractor}`, schedule.version)));
    picker.append(derived);
  }
  picker.value = selectedRateVersion;
}

byId("rate-version").addEventListener("change", event => {
  selectedRateVersion = event.target.value;
  showRateCard(byId("start"));
  byId("rate-version").focus();
});

function makeRateCsv(version) {
  const changes = getRateChanges(version);
  const quote = value => '"' + String(value ?? "").replaceAll('"', '""') + '"';
  const safeText = value => /^[\s]*[=+@-]/.test(value || "") ? "'" + value : value;
  const records = rateEntries.map(({key, category, row}) => {
    const current = { ...row, ...changes[key] };
    const metadata = [key, category, safeText(row.item_code || row.serial_no), safeText(row.description), safeText(row.unit), row.source_file];
    return [...metadata, ...editableFields.map(field => editableRate(current[field]))];
  });
  return [csvHeaders, ...records].map(row => row.map(quote).join(",")).join("\r\n") + "\r\n";
}

function exportRateVersion(version = selectedRateVersion) {
  if (typeof version !== "string") version = selectedRateVersion;
  const url = URL.createObjectURL(new Blob(["\uFEFF", makeRateCsv(version)], { type: "text/csv;charset=utf-8" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = `ESTI-rates-${version}.csv`;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function parseRateCsv(text) {
  const records = [];
  let record = [], field = "", quoted = false, afterQuote = false;
  const addField = () => { record.push(field); field = ""; afterQuote = false; };
  for (let index = text.charCodeAt(0) === 0xfeff ? 1 : 0; index < text.length; index++) {
    const char = text[index];
    if (quoted) {
      if (char !== '"') field += char;
      else if (text[index + 1] === '"') { field += '"'; index++; }
      else { quoted = false; afterQuote = true; }
    } else if (char === ",") addField();
    else if (char === "\r" || char === "\n") {
      addField();
      if (record.length > 1 || record[0] !== "") records.push(record);
      record = [];
      if (char === "\r" && text[index + 1] === "\n") index++;
    } else if (char === '"' && field === "" && !afterQuote) quoted = true;
    else if (char === '"' || afterQuote) throw new Error(`Invalid CSV quoting near record ${records.length + 1}.`);
    else field += char;
  }
  if (quoted) throw new Error("The CSV ends inside a quoted field.");
  if (record.length || field || afterQuote) { addField(); records.push(record); }
  return records;
}

function reviewRateCsv(text, base) {
  const [headers, ...rows] = parseRateCsv(text);
  if (!headers || headers.length !== csvHeaders.length || csvHeaders.some(header => !headers.includes(header))) {
    throw new Error("Use the exported CSV template and keep all column headers.");
  }
  const positions = Object.fromEntries(headers.map((header, index) => [header, index]));
  const previous = getRateChanges(base);
  const changes = {};
  const seen = new Set();
  let changedRows = 0;
  rows.forEach((row, index) => {
    const key = row[positions.row_id];
    const entry = rateEntryByKey.get(key);
    if (row.length !== headers.length || !entry || seen.has(key)
        || row[positions.category] !== entry.category || row[positions.source_file] !== entry.row.source_file) {
      throw new Error(`Record ${index + 2} has an invalid, duplicate, or mismatched row ID.`);
    }
    seen.add(key);
    const fields = rateFields[entry.category];
    const override = {};
    let changed = false;
    for (const field of editableFields) {
      const input = row[positions[field]].trim();
      if ((input && !decimalRate.test(input)) || (input && !fields.includes(field))) {
        throw new Error(`Record ${index + 2}, ${field}: enter a nonnegative decimal in a rate column for this category.`);
      }
      if (!fields.includes(field)) continue;
      const original = entry.row[field] || "";
      const prior = previous[key]?.[field] ?? original;
      const value = input === editableRate(prior) ? prior : input;
      if (value !== prior) changed = true;
      if (value !== original) override[field] = value;
    }
    if (changed) changedRows++;
    if (Object.keys(override).length) changes[key] = override;
  });
  if (seen.size !== rateEntries.length) throw new Error(`Keep every exported record. Found ${seen.size} of ${rateEntries.length}.`);
  return { changes, changedRows };
}

function showRateWizard(container) {
  const base = selectedRateVersion;
  const screen = byId("rate-card-panel");
  screen.innerHTML = panel("Rate creator wizard", `
    <p>1. Export the base version. 2. Edit its rate columns and save as UTF-8 CSV. 3. Upload, review and create a new version.</p>
    <p>Keep the row IDs and all records. Enter decimal rates without currency symbols or thousands separators. Leave unavailable rates blank.</p>
    <div class="start-actions"><button type="button" class="secondary" id="wizard-export">Export base CSV</button></div>
    <form id="rate-wizard">
      <div class="fields">
        <label>New main version (e.g. 2026-27-Q1)<input id="new-rate-version" maxlength="10" required></label>
        <label>Edited CSV<input type="file" id="rate-file" accept=".csv,text/csv" required></label>
      </div>
      <p id="wizard-status" role="status"></p>
      <div class="start-actions">
        <button type="submit">Review changes</button>
        <button type="button" id="wizard-create" disabled>Create version</button>
        <button type="button" class="secondary" id="wizard-cancel">Cancel</button>
      </div>
    </form>`);
  const nameInput = byId("new-rate-version");
  const fileInput = byId("rate-file");
  const status = byId("wizard-status");
  const create = byId("wizard-create");
  let review;
  let request = 0;
  const invalidate = () => { request++; review = undefined; create.disabled = true; status.textContent = ""; };
  nameInput.addEventListener("input", invalidate);
  fileInput.addEventListener("change", invalidate);
  byId("wizard-export").addEventListener("click", () => exportRateVersion(base));
  byId("wizard-cancel").addEventListener("click", () => showRateCard(container));
  byId("rate-wizard").addEventListener("submit", async event => {
    event.preventDefault();
    invalidate();
    const token = request;
    const name = nameInput.value.trim().toUpperCase();
    try {
      if (!isQuarterRateVersion(name)) throw new Error("Use YYYY-YY-Q1, Q2, or Q3 with consecutive financial years, for example 2026-27-Q1.");
      if (mainRateVersionNames().includes(name)) {
        throw new Error("That version already exists. Choose a different name.");
      }
      if (fileInput.files[0].size > 8 * 1024 * 1024) throw new Error("The CSV exceeds 8 MiB.");
      const result = reviewRateCsv(await fileInput.files[0].text(), base);
      if (token !== request || !screen.isConnected) return;
      review = { ...result, name };
      status.textContent = `${result.changedRows.toLocaleString("en-IN")} of ${rateEntries.length.toLocaleString("en-IN")} records changed from ${base}.`;
      create.disabled = false;
    } catch (error) {
      if (token === request) status.textContent = error.message;
    }
  });
  create.addEventListener("click", () => {
    if (!review) return;
    const next = new Map(rateVersions).set(review.name, review.changes);
    try { localStorage.setItem(rateStorageKey, JSON.stringify(Object.fromEntries(next))); }
    catch { status.textContent = "The browser could not save this version. Keep the edited CSV and try again."; return; }
    rateVersions.set(review.name, review.changes);
    selectedRateVersion = review.name;
    showRateCard(container);
    byId("rate-version").focus();
  });
  nameInput.focus();
}

function isQuarterRateVersion(name) {
  const parts = /^(\d{4})-(\d{2})-Q[1-3]$/.exec(name);
  return Boolean(parts && (Number(parts[1]) + 1) % 100 === Number(parts[2]));
}
