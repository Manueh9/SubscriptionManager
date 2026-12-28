// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { CSSProperties } from "react";

import { VENTANAS_SKIN } from "../../lib/cardSkins";
import styles from "./WindowCascade.module.css";

const { cascade, windows, taskbar } = VENTANAS_SKIN;

// §5.3 — window i's delay, so it starts in the slot given by `cascade.startSlots[i]` and steps
// forward one slot every `stepSeconds`.
function delayFor(index: number) {
  return -((5 - index) % 5) * cascade.stepSeconds;
}

function DocBody() {
  return (
    <>
      <div className={styles.docToolbar} />
      <div className={styles.docTitleBlock} />
      <div className={styles.docLine} style={{ top: 27, width: 136 }} />
      <div className={styles.docLine} style={{ top: 34, width: 124 }} />
      <div className={styles.docLine} style={{ top: 41, width: 138 }} />
      <div className={styles.docLine} style={{ top: 48, width: 96 }} />
      <div className={styles.docLine} style={{ top: 70, width: 110 }} />
      <div className={styles.docWriteLine} />
      <div className={styles.docCursor} />
    </>
  );
}

function SheetBody() {
  const cells = Array.from({ length: 5 }, (_, row) => Array.from({ length: 4 }, (_, col) => ({ row, col }))).flat();
  return (
    <>
      <div className={styles.sheetFormulaBar}>fx</div>
      <div className={styles.sheetColHeaders}>
        <div className={styles.sheetColB} />
      </div>
      <div className={styles.sheetRowHeaders} />
      <div className={styles.sheetGrid}>
        {cells.map(({ row, col }) => (
          <div key={`${row}-${col}`} className={styles.sheetValue} style={{ top: row * 11 + 4, left: col * 31 + 6 }} />
        ))}
        <div className={styles.sheetSelection}>
          <div className={styles.sheetFillHandle} />
        </div>
      </div>
    </>
  );
}

function SlidesBody() {
  const bars = [
    { height: 14, color: "#F0A58A" },
    { height: 23, color: "#E4683D" },
    { height: 32, color: "#C43E1C" },
  ];
  return (
    <>
      <div className={styles.slidesRail}>
        <div className={styles.slidesThumb} style={{ top: 4 }} />
        <div className={`${styles.slidesThumb} ${styles.slidesThumbActive}`} style={{ top: 22 }} />
        <div className={styles.slidesThumb} style={{ top: 40 }} />
      </div>
      <div className={styles.slidesSlide}>
        <div className={styles.slidesTitle} />
        <div className={styles.slidesText} style={{ top: 17, width: 56 }} />
        <div className={styles.slidesText} style={{ top: 22, width: 48 }} />
        <div className={styles.slidesText} style={{ top: 27, width: 52 }} />
        {bars.map((bar, i) => (
          <div
            key={i}
            className={styles.slidesBar}
            style={{
              left: 68 + i * 13,
              height: bar.height,
              background: bar.color,
              animationDelay: `calc(var(--delay) + ${i * 0.12}s)`,
            }}
          />
        ))}
      </div>
    </>
  );
}

function MailBody() {
  const rows = [
    { color: "#0F6CBD", isNew: true },
    { color: "#C43E1C", isNew: false },
    { color: "#107C41", isNew: false },
    { color: "#7719AA", isNew: false },
  ];
  return (
    <>
      <div className={styles.mailList}>
        <div className={styles.mailListInner}>
          {rows.map((row, i) => (
            <div key={i} className={`${styles.mailRow} ${row.isNew ? styles.mailRowNew : ""}`}>
              <span className={styles.mailDot} style={{ background: row.color }} />
              <div className={styles.mailLines}>
                <span
                  className={`${styles.mailLine} ${row.isNew ? styles.mailLineDark : ""}`}
                  style={{ width: row.isNew ? "80%" : "70%" }}
                />
                <span className={styles.mailLine} style={{ width: "50%" }} />
              </div>
            </div>
          ))}
        </div>
      </div>
      <div className={styles.mailReading}>
        <div className={styles.mailSubject} />
        <div className={styles.mailSender} />
        <div className={styles.mailSeparator} />
        <div className={styles.mailBody} />
        <div className={styles.mailBody} style={{ width: "75%" }} />
        <div className={styles.mailBody} style={{ width: "85%" }} />
        <div className={styles.mailBody} style={{ width: "60%" }} />
        <div className={styles.mailButton} />
      </div>
    </>
  );
}

function NotesBody() {
  const tabs = ["#7719AA", "#D83B01", "#0F6CBD", "#107C41"];
  return (
    <>
      <div className={styles.notesRail}>
        {tabs.map((color, i) => (
          <div key={i} className={styles.notesTab} style={{ top: 8 + i * 10, background: color, opacity: i === 0 ? 1 : 0.55 }} />
        ))}
      </div>
      <div className={styles.notesHeader} />
      <div className={styles.notesDate} />
      <div className={styles.notesSeparator} />
      <svg
        className={styles.notesInk}
        width="124"
        height="46"
        viewBox="0 0 124 46"
        fill="none"
        stroke="#7719AA"
        strokeWidth={2}
        strokeLinecap="round"
        strokeLinejoin="round"
      >
        <path
          className={styles.notesInkPath}
          pathLength={160}
          d="M4 20 C 10 6, 18 6, 22 18 S 32 30, 38 16 S 50 4, 56 18 S 68 28, 74 14 S 88 6, 94 18 S 106 26, 118 12 M6 38 C 30 34, 70 40, 112 35"
        />
      </svg>
    </>
  );
}

const BODIES = { doc: DocBody, sheet: SheetBody, slides: SlidesBody, mail: MailBody, notes: NotesBody };

function AppWindow({ win, index }: { win: (typeof windows)[number]; index: number }) {
  const delay = delayFor(index);
  const startSlot = cascade.slots[cascade.startSlots[index]];
  const Body = BODIES[win.id];
  return (
    <div
      className={styles.window}
      aria-hidden="true"
      style={
        {
          left: cascade.left,
          top: cascade.top,
          width: cascade.width,
          height: cascade.height,
          borderRadius: cascade.radius,
          "--delay": `${delay}s`,
          transform: startSlot.transform,
          opacity: startSlot.opacity,
          filter: startSlot.filter,
          zIndex: startSlot.z,
        } as CSSProperties
      }
    >
      <div className={styles.titleBar} style={{ background: win.color }}>
        <span className={styles.titleName}>{win.title}</span>
        <div className={styles.titleButtons}>
          <span className={styles.btnMin} />
          <span className={styles.btnMax} />
          <span className={styles.btnClose} />
        </div>
      </div>
      <div className={styles.body}>
        <Body />
      </div>
    </div>
  );
}

function Taskbar() {
  return (
    <div
      className={styles.taskbar}
      aria-hidden="true"
      style={{
        left: taskbar.left,
        top: taskbar.top,
        width: taskbar.width,
        height: taskbar.height,
        background: taskbar.bg,
        boxShadow: `inset 0 0 0 1px ${taskbar.border}`,
      }}
    >
      {windows.map((win, i) => (
        <div key={win.id} className={styles.taskItem} style={{ "--delay": `${delayFor(i)}s` } as CSSProperties}>
          <div
            className={styles.chip}
            style={{ background: `linear-gradient(135deg, rgba(255,255,255,0.18) 0%, rgba(0,0,0,0.18) 100%), ${win.color}` }}
          />
          <div className={styles.dot} />
          <div className={styles.activeBar} style={{ background: win.color }} />
        </div>
      ))}
    </div>
  );
}

// lib/cardSkins.ts § VENTANAS_SKIN — Microsoft 365's cascading app windows (§5) plus the
// taskbar (§5.5) tracking whichever one is in front. Each window's own content animation
// shares its window's `--delay` custom property, so they always stay in sync without any
// extra JS coordination — see DAZN's SportsCycle for the same pattern.
export default function WindowCascade() {
  return (
    <>
      <div className={styles.stack}>
        {windows.map((win, i) => (
          <AppWindow key={win.id} win={win} index={i} />
        ))}
      </div>
      <Taskbar />
    </>
  );
}
