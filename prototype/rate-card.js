"use strict";

const rateColumns = {
  Materials: [
    ["Code", "serial_no"], ["Description", "description"], ["Category", "category"],
    ["Unit", "unit"], ["Market rate (INR)", "market_rate_inr"], ["HSN", "hsn_code"], ["GST", "gst"]
  ],
  Works: [
    ["Item code", "item_code"], ["Work specification", "description"], ["Unit", "unit"],
    ["Rate (INR)", "rate_inr"], ["Row type", "row_type"]
  ],
  Labour: [
    ["Code", "serial_no"], ["Description", "description"], ["Employment class", "employment_class"],
    ...[1, 2, 3].flatMap(zone => [
      [`Zone ${zone} basic`, `zone_${zone}_basic`], [`Zone ${zone} DA`, `zone_${zone}_da`],
      [`Zone ${zone} total (INR)`, `zone_${zone}_total`]
    ])
  ],
  "Hire charges": [
    ["Code", "serial_no"], ["Description", "description"], ["Unit", "unit"],
    ["Operating cost (INR)", "operating_cost_inr"]
  ]
};
const rateSidebar = byId("rate-nav");
const rateChapterSection = byId("rate-chapter-section");
let selectedRateCategory = "Works";
let selectedWorkChapter = "";
let workCategoriesExpanded = true;
let worksView = "items";
const rowsPerPage = 50;

const workChapters = new Map();
let workChapter = "";
let workSource = "";
const workChapterByIndex = rateCardData.Works.map(row => {
  if (workSource !== row.source_file) {
    workChapter = "";
    workSource = row.source_file;
  }
  const heading = row.row_type === "heading" && /^(\d+)\.0\s+/.exec(row.description);
  const code = /^(\d+)(?:\.|$)/.exec(row.item_code || "");
  if (heading) {
    workChapter = heading[1];
    workChapters.set(workChapter, row.description);
  } else if (code && row.row_type === "item") {
    workChapter = code[1];
    const inferred = { "1": "1 · Earthwork", "2": "2 · Concrete work" };
    if (!workChapters.has(workChapter)) workChapters.set(workChapter, inferred[workChapter] || `Chapter ${workChapter}`);
  }
  return workChapter;
});

const workParentRows = new Set();
const latestWorkByCode = new Map();
const workParentsByIndex = rateCardData.Works.map((row, index) => {
  if (row.row_type !== "item" || !row.item_code) return [];
  const parts = row.item_code.trim().split(".");
  const references = [];
  for (let length = 1; length < parts.length; length++) {
    const key = `${row.source_file}:${parts.slice(0, length).join(".")}`;
    const parent = latestWorkByCode.get(key);
    if (parent === undefined) continue;
    workParentRows.add(parent);
    references.push(rateCardData.Works[parent].description);
  }
  latestWorkByCode.set(`${row.source_file}:${row.item_code.trim()}`, index);
  return [...new Set(references)].filter(description => description !== row.description);
});

function renderWorkSpecification(cell, parents, specification) {
  if (!parents.length) {
    cell.textContent = specification;
    return;
  }
  parents.forEach(text => {
    const line = document.createElement("p");
    line.textContent = text;
    cell.append(line);
  });
  const subItem = document.createElement("strong");
  subItem.className = "work-sub-item";
  subItem.textContent = specification;
  cell.append(subItem);
}

function populateWorkChapters(picker, current = "") {
  picker.replaceChildren(new Option("All work categories", ""), ...[...workChapters]
    .sort(([a], [b]) => Number(a) - Number(b))
    .map(([number, title]) => new Option(title, number)));
  picker.value = current;
}

function showRateCard(container) {
  renderVersionOptions();
  const works = selectedRateCategory === "Works";
  const notes = works && worksView === "notes";
  const agreement = frozenAgreementVersions().find(schedule => schedule.version === selectedRateVersion);
  rateSidebar.replaceChildren();
  Object.entries(rateCardData).forEach(([category, rows]) => {
    const button = document.createElement("button");
    button.type = "button";
    button.dataset.category = category;
    button.textContent = `${category} (${rows.length.toLocaleString("en-IN")})`;
    if (category === selectedRateCategory && category !== "Works") button.setAttribute("aria-current", "page");
    button.addEventListener("click", () => {
      if (category === "Works" && selectedRateCategory === "Works") {
        workCategoriesExpanded = !workCategoriesExpanded;
        setWorkCategoryVisibility(button);
        return;
      }
      if (category === "Works") {
        workCategoriesExpanded = true;
        worksView = "items";
      }
      selectedRateCategory = category;
      showRateCard(container);
      rateSidebar.querySelector(`[data-category="${category}"]`).focus();
    });
    if (category === "Works") {
      const group = document.createElement("div");
      group.className = "rate-works-group";
      button.setAttribute("aria-controls", rateChapterSection.id);
      setWorkCategoryVisibility(button);
      group.append(button, rateChapterSection);
      rateSidebar.append(group);
    } else rateSidebar.append(button);
  });
  rateChapterSection.querySelectorAll("[data-works-view]").forEach(button => {
    if (works && button.dataset.worksView === worksView) button.setAttribute("aria-current", "page");
    else button.removeAttribute("aria-current");
    button.onclick = () => {
      worksView = button.dataset.worksView;
      showRateCard(container);
      button.focus();
    };
  });

  byId("rate-card-panel")?.remove();
  container.insertAdjacentHTML("beforeend", `<div id="rate-card-panel" class="start-content">${panel(
    `${notes ? "Work notes" : selectedRateCategory} <span id="rate-version-label"></span>`, `
    <p id="rate-agreement-context" hidden></p>
    <div class="start-actions">
      <button type="button" class="secondary" id="rate-export">Export rates to CSV</button>
      <button type="button" id="rate-create">Rate creator wizard</button>
    </div>
    <label>${notes ? "Search notes" : "Search by code or description"}<input type="search" id="rate-search" autocomplete="off"></label>
    <p id="rate-count" role="status"></p>
    <div id="rate-results"></div>
    <div class="start-actions">
      <button type="button" class="secondary" id="rate-previous">Previous page</button>
      <button type="button" class="secondary" id="rate-next">Next page</button>
    </div>` )}</div>`);

  const search = byId("rate-search");
  const chapterPicker = byId("rate-chapter");
  populateWorkChapters(chapterPicker, selectedWorkChapter);
  byId("rate-version-label").textContent = `· ${selectedRateVersion}`;
  if (agreement) {
    const context = byId("rate-agreement-context");
    context.hidden = false;
    context.textContent = `Frozen agreement for ${agreement.contractor} · ${project.name} · Base ${agreement.base}`;
    byId("rate-create").disabled = true;
  }
  byId("rate-export").addEventListener("click", exportRateVersion);
  byId("rate-create").addEventListener("click", () => showRateWizard(container));
  const previous = byId("rate-previous");
  const next = byId("rate-next");
  const columns = notes ? [["Work category", "work_chapter"], ["Note", "description"]] : [...rateColumns[selectedRateCategory]];
  columns.push(["Source file", "source_file"]);
  if (selectedRateCategory !== "Labour") columns.push(["Source page", "source_page"]);
  const results = byId("rate-results");
  results.innerHTML = table(columns.map(([label]) => label), []);
  const body = results.querySelector("tbody");
  results.querySelector("table").classList.add("rate-table");
  let page = 0;

  function renderRows() {
    const query = search.value.trim().toLowerCase();
    const rows = versionRows(selectedRateCategory).map((row, index) => ({ row, index })).filter(({ row, index }) => {
      if (works && selectedWorkChapter && workChapterByIndex[index] !== selectedWorkChapter) return false;
      if (notes) return row.row_type === "note" && row.description.toLowerCase().includes(query);
      if (works && (["heading", "note"].includes(row.row_type)
          || (workParentRows.has(index) && !row.unit && !row.rate_inr))) return false;
      const parents = works ? workParentsByIndex[index] : [];
      return [row.item_code, row.serial_no, row.description, ...parents].some(value => value?.toLowerCase().includes(query));
    });
    const offset = page * rowsPerPage;
    const visible = rows.slice(offset, offset + rowsPerPage);
    body.replaceChildren();
    visible.forEach(({ row, index }) => {
      const tr = body.insertRow();
      columns.forEach(([, key]) => {
        const cell = tr.insertCell();
        if (key === "description") {
          cell.classList.add("rate-description");
          renderWorkSpecification(cell, works ? workParentsByIndex[index] : [], row[key]);
        } else cell.textContent = (key === "work_chapter" ? workChapters.get(workChapterByIndex[index]) : row[key]) || "—";
      });
    });
    byId("rate-count").textContent = rows.length
      ? `${offset + 1}–${offset + visible.length} of ${rows.length.toLocaleString("en-IN")} ${notes ? "notes" : "records"}`
      : notes ? "No matching notes." : "No matching records.";
    previous.disabled = page === 0;
    next.disabled = offset + visible.length >= rows.length;
  }
  search.addEventListener("input", () => { page = 0; renderRows(); });
  chapterPicker.onchange = () => { selectedWorkChapter = chapterPicker.value; page = 0; renderRows(); };
  previous.addEventListener("click", () => { page--; renderRows(); });
  next.addEventListener("click", () => { page++; renderRows(); });
  renderRows();
}

function setWorkCategoryVisibility(button) {
  const expanded = selectedRateCategory === "Works" && workCategoriesExpanded;
  button.setAttribute("aria-expanded", String(expanded));
  rateChapterSection.hidden = !expanded;
}
