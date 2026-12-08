# Glossary

| Term | Meaning |
| --- | --- |
| **Model** | A 3D design owned by a PrintX user. Has one or more versions. |
| **Model version** | An immutable set of files (mesh + thumbnails + metadata) of a model. |
| **Generation job** | An AI request (text or image to 3D) that produces a model version. |
| **Provider** | An external AI 3D service, reached through an `IModelGenerator` adapter. |
| **Listing** | A model version offered in the marketplace, with price and licence. |
| **Credits** | Platform currency for AI generation, bought in Billing. |
| **Print order** | A PrintX customer's request to print model versions. Lives in PrintX Orders. |
| **Quote** | Price and time estimate from PrintY for a print order. |
| **Print job** | One print run on one printer in PrintY. An order can have several jobs. |
| **Organization** | Owner of sites and printers in PrintY (platform farm or third party). |
| **Site** | A physical location with printers and one edge agent. |
| **Printer** | A physical 3D printer with capabilities (build volume, nozzle, materials). |
| **Printer pool** | A set of printers a PrintX user may print on, with access rules. |
| **Edge agent** | `PrintY.Agent`, runs on site, connects out to PrintY, talks to printers' local APIs. |
| **Filament / spool** | Material type and a physical roll with remaining weight. |
| **Slice profile** | Slicer settings per printer + material. |
| **G-code** | Sliced printer instructions produced by the slicer worker. |
| **Module** | A bounded context inside a product host (for example Catalog, Fleet). |
| **Slice (vertical)** | One use case folder: request, validator, handler, endpoint, tests. Not to be confused with slicing a model. |
