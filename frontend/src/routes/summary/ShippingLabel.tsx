// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { CAJA_SKIN } from "../../lib/cardSkins";
import styles from "./ShippingLabel.module.css";

const { shippingLabel: label } = CAJA_SKIN;

// lib/cardSkins.ts § CAJA_SKIN.shippingLabel — a decorative shipping sticker, front face only.
// Its order number and barcode are fixed and fake, never real expense data (§5.2's own note).
export default function ShippingLabel() {
  return (
    <div
      className={styles.label}
      aria-hidden="true"
      style={{
        left: label.left,
        top: label.top,
        width: label.width,
        height: label.height,
        transform: `rotate(${label.rotate}deg)`,
        background: label.paper,
      }}
    >
      <div className={styles.topRow} style={{ color: label.ink }}>
        <span>ENVÍO</span>
        <span>1 DE 1</span>
      </div>
      <div className={styles.barcode}>
        {label.barcode.map((width, i) => (
          <span key={i} style={{ width, height: "100%", background: i % 2 === 0 ? label.ink : "transparent" }} />
        ))}
      </div>
      <div className={styles.badge} style={{ background: label.badgeColor }}>
        {label.badge}
      </div>
      <p className={styles.order} style={{ color: "rgba(26, 26, 26, 0.7)" }}>
        {label.order}
      </p>
    </div>
  );
}
