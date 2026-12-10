# BIM estimating workflow case study

## Research findings

The CPWD Works Manual describes a detailed estimate as supported by drawings and specifications, with SOR rates for covered work and market rates for the remaining work. ESTI therefore keeps a custom scope item, its work specification, the measurement evidence and its rate decision distinct. [CPWD Works Manual 2022, definitions](https://cpwd.gov.in/Publication/CPWD_Works_Manual_2022_13122022.pdf#page=24)

The BIM quantity takeoff code-mapping study links model components to construction work classifications, then applies the corresponding quantity rules. It distinguishes component geometry from the quantities produced under a measurement standard. For ESTI, this supports checking a saved, unit-compatible mapping before takeoff and retaining the measurement source and formula for review. The study's examples use Revit and Chinese measurement rules. [Design and Implementation of Quantity Calculation Method Based on BIM Data](https://www.mdpi.com/2071-1050/14/13/7797)

## ESTI comparison

| Scenario | Before refinement | Refined workflow |
| --- | --- | --- |
| Several items selected | Mapping opened on the first catalogue item, even if it was already mapped. | The specification table lists every checked item with its own dropdown. From a row's browser, move directly to the next item needing mapping. |
| Selected item has no compatible saved mapping | The mapping screen could advance to measurement, where the creation command was disabled. | The measurement table lists the missing prerequisite and offers editable rows for items that are ready. |
| Custom screen absent from the BIM list | A project-local rectangular-area item can be defined and mapped. | The custom item uses the same readiness check as a standard item. A 2 m × 1.5 m screen entered three times yields 9 m². |
| Standard footing | A mapped footing can be measured with its documented dimensions. | The workflow still yields 3.6 m³ from 2 m × 1.5 m × 0.4 m × three. Scope, specification and takeoff remain separately reviewable. |

Readiness is per item. A ready item can proceed while mappings for other selected items are pending. A saved building and level, a supported measurement editor and a compatible specification are required to proceed from mapping. Rate selection and contractual quantity review remain later steps. The cases use synthetic inputs and evaluate workflow behavior.

The mapping queue counts saved building and level overrides and flags items whose saved choices cannot be used with their supported measurement units. The measurement specification selector shows the code, description, unit and source. Live WinUI checks exercised the pending-item queue with a foundation and a custom screen, confirmed the unmapped footing was blocked on both entry paths, and saved the footing at 3.6 m³ and the screen at 9 m². All 168 automated tests passed.
