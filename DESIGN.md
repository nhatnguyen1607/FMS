---
name: FMS VKU
description: Clear, dense work screens for faculty staff
colors:
  primary: "#2B6CB0"
  primary-dark: "#1B365D"
  accent: "#F39C1F"
  research: "#6B46C1"
  success: "#2F855A"
  warning: "#B7791F"
  danger: "#C53030"
  page: "#F8FAFC"
  surface: "#FFFFFF"
  border: "#CBD5E1"
  text: "#1B2438"
  text-muted: "#5A6478"
typography:
  headline:
    fontFamily: "Be Vietnam Pro, Segoe UI, sans-serif"
    fontSize: "1.625rem"
    fontWeight: 700
  title:
    fontSize: "1.0625rem"
    fontWeight: 600
  body:
    fontSize: "0.875rem"
    fontWeight: 400
    lineHeight: 1.5
  label:
    fontSize: "0.875rem"
    fontWeight: 600
rounded:
  control: "9px"
  panel: "14px"
spacing:
  tight: "8px"
  base: "16px"
  section: "24px"
---

# Design standard

`frontend/src/styles/tokens.css` holds the values. This file says how to use them. When both disagree, fix one of them; do not add a third value.

## Overview

People open FMS to find someone or something, check it, and act. A screen is good when the answer is visible without clicking. Familiar patterns win over original ones. The frame (navy sidebar, white top bar, pale page), the VKU logo and Be Vietnam Pro stay.

## Colors

- Blue: main action, link, current selection. One filled blue button per screen area.
- Violet: research only. Green: done, approved, active. Amber: needs attention. Red: violation, blocked, removal.
- Colour never stands alone; a word goes with it.
- Navy is for the sidebar and table headers. Orange is for the logo and sign-in page only.

## Typography

- One family. Page title 26px, section title 17px, everything else 14px. Nothing smaller than 14px.
- Weight separates: names and values 600, labels and secondary text 400 to 500 in the muted colour.
- Numbers and dates use tabular figures. Dates are `dd/MM/yyyy`.

## Layout

- Page: title with one line that says what the screen shows, then filters, then content. Content starts within the first screen.
- Content fills the width up to 1470px. A page never ends as one small box in an empty area: group related facts into sections side by side, and stack them on a phone.
- 8px inside a group, 16px between groups, 24px between sections. Edges of neighbouring blocks line up.
- Check 1440, 1100, 860 and 390 pixels. No sideways scrolling of the page.

## Elevation & Depth

Flat. White panels with a thin border on the pale page. No shadows except on dialogs. No gradients, except the dark fade over the campus photo on the sign-in page so the white title stays readable.

## Shapes

Panels 14px, controls 9px. Badges 5px with a border.

## Components

- **Table**: one fact per column. Never join two facts in one cell when people filter or compare by one of them. Column order: who or what, where, role or status, actions last. An empty cell shows a muted `—`. Several rows for one person are joined by a shared first cell. Alternating rows use the pale page colour, and only the row the person points at changes colour.
- **Table on a phone**: each record becomes a block; every value keeps its label. Links are as tall as a button.
- **Row actions**: quiet outline buttons, the same place in every row. Removal is red and asks first.
- **Filters**: one row above the table, the count of results beside them. Filters match the columns. On a phone only the first one shows, and `Bộ lọc` opens the rest.
- **Facts list**: label above value, or label left and value right in fixed columns. A missing value shows `Chưa cập nhật` in the muted colour. Do not hide it and do not invent one.
- **Badge**: status and role only.
- **States**: loading, empty, error with a way to retry, disabled, focus. An empty state says what to do next.
- **Menu**: groups open one at a time and the group of the current screen starts open. A group with one screen shows that screen directly. The records of the unit and the person's own ones share one menu item and switch with tabs at the top of the page. Notifications open from the bell only.
- **Date field**: `DateInput`, never `type="date"`, because the browser shows its own language there. People type `ngày/tháng/năm` or open the calendar.
- **Control height**: `--control-height`, and `--control-compact` for buttons in a table row. Both are at least 44px on a touch screen. A list shows 20 records a page, 10 on a phone.
- **Time field**: a text field for `giờ:phút` in 24 hours (`time-input.ts`), never `type="time"`, for the same reason.
- **Forms**: open next to what they change, labels above fields, the main button first. `useFormProblems` shows every problem at its field and moves the focus to the first one. `useUnsavedForm` asks before typed text is lost.
- **File field**: `FileInput` shows `Chọn tệp PDF`, the chosen name with its size, and `Bỏ chọn`. Never use a bare file input, whose words follow the browser's language.
- **File upload**: `UploadProgress` stands above the buttons, shows the percentage and lets the person cancel.

## Dashboard

- Desktop order: summary cards across the top, then department hours chart (2/3) beside `Cần xử lý` (1/3), then `Chờ bạn duyệt`. Lecturer puts this week's timetable first; Secretary puts `Chờ bạn duyệt` first. Missing blocks let the remaining blocks fill the width.
- At 860px and below: `Chờ bạn duyệt`, `Cần xử lý`, cards in two columns (one column at 480px and below), then chart.
- Summary cards use a left coloured edge (hours blue, papers violet, warnings red, waiting amber), one large tabular figure, one line naming the year or semester, and act as a single link.
- The department hours chart uses plain HTML and CSS horizontal bars (`Giảng dạy` blue, `Nghiên cứu` violet) with values at the end and a dashed 100% line. Bars above 100% stay inside the track, and labels remain readable without colour and by screen readers.
- Unconfigured numbers show `Chưa cấu hình` with what is missing, who enters it, and a link to `Hệ số và định mức`. When no department has a percentage, the chart says so once and the hours card is left out. Never show `0` while loading or as a substitute for missing data.

## Do's and Don'ts

- Do show where a person works wherever a person is listed.
- Do use the shared components in `frontend/src/shared/` before writing a new one.
- Don't add decoration, numbers or cards that carry no information people asked for.
- Don't put a card inside a card.
- Don't use small capitals, a label above a page title, emoji or symbols as icons.
