# Graph Report - Test data  (2026-12-08)

## Corpus Check
- cluster-only mode — file stats not available

## Summary
- 118 nodes · 148 edges · 16 communities (2 shown, 14 thin omitted)
- Extraction: 100% EXTRACTED · 0% INFERRED · 0% AMBIGUOUS
- Token cost: 625 input · 165 output

## Community Hubs (Navigation)
- Request Handling and Operations
- Code Snippets and Math Utilities
- Financial Sample Data
- Property Retrieval Handler
- Financial Sample Data Variant
- Update Operations Handler
- Hand and Baby Photo
- Data Import Handler

## God Nodes (most connected - your core abstractions)
1. `Handler Pattern` - 13 edges
2. `BaseHandler` - 7 edges
3. `BulkUpsertHandler` - 5 edges
4. `BulkCreateHandler` - 4 edges
5. `BulkDeleteHandler` - 4 edges
6. `ListHandler` - 4 edges
7. `kt()` - 3 edges
8. `reveal()` - 3 edges
9. `BulkRecreateHandler` - 3 edges
10. `CreateHandler` - 3 edges

## Surprising Connections (you probably didn't know these)
- `Handler Pattern` --conceptually_related_to--> `LookupHandler`  [EXTRACTED]
  handler.txt → LookUpHandler.pdf
- `LookupHandler` --inherits--> `ListHandler`  [EXTRACTED]
  LookUpHandler.pdf → ListHandler.md
- `LookupTreeHandler` --inherits--> `LookupHandler`  [EXTRACTED]
  LookupTreeHandler.md → LookUpHandler.pdf
- `BaseHandler` --uses--> `Handler concurrency limiter`  [EXTRACTED]
  basehandler.md → handler-concurrency-limiter.md
- `ExportExcelForReportHandlerBase` --inherits--> `BaseHandler`  [EXTRACTED]
  ExportExcelForReportHandlerBase.md → basehandler.md

## Import Cycles
- None detected.

## Communities (16 total, 14 thin omitted)

### Community 1 - "Request Handling and Operations"
Cohesion: 0.17
Nodes (20): BaseHandler, BulkCreateHandler, BulkDeleteHandler, BulkRecreateHandler, BulkUpsertHandler, CreateHandler, DeleteAllHandler, DeleteHandler (+12 more)

### Community 3 - "Code Snippets and Math Utilities"
Cohesion: 0.18
Nodes (4): kt(), line_len(), op0(), reveal()

## Knowledge Gaps
- **11 isolated node(s):** `ExportExcelForReportHandlerBase`, `Handler concurrency limiter`, `LookupTreeHandler`, `PaginatedSpecifiedPropertiesHandler`, `UpdateSpecifiedPropertiesHandler` (+6 more)
  These have ≤1 connection - possible missing edges or undocumented components. (Counts symbols only; 68 node(s) total have ≤1 connection when file, concept and rationale nodes are included.)
- **14 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **What connects `ExportExcelForReportHandlerBase`, `Handler concurrency limiter`, `LookupTreeHandler` to the rest of the system?**
  _11 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Settings and Metadata Management` be split into smaller, more focused modules?**
  _Cohesion score 0.044444444444444446 - nodes in this community are weakly interconnected._