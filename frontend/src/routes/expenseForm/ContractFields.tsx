// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import type { NoticeUnit } from "../../api/types";
import { ALL_NOTICE_UNITS, NOTICE_UNIT_LABELS } from "../../lib/noticeUnit";
import styles from "./FormFields.module.css";

interface ContractFieldsProps {
  commitmentEnabled: boolean;
  commitmentEndDate: string;
  earlyCancellationFee: string;
  onCommitmentEnabledChange: (value: boolean) => void;
  onCommitmentEndDateChange: (value: string) => void;
  onEarlyCancellationFeeChange: (value: string) => void;

  promoEnabled: boolean;
  promoEndDate: string;
  priceAfterPromo: string;
  onPromoEnabledChange: (value: boolean) => void;
  onPromoEndDateChange: (value: string) => void;
  onPriceAfterPromoChange: (value: string) => void;

  trialEnabled: boolean;
  trialEndDate: string;
  onTrialEnabledChange: (value: boolean) => void;
  onTrialEndDateChange: (value: string) => void;

  noticeEnabled: boolean;
  noticeAmount: string;
  noticeUnit: NoticeUnit;
  onNoticeEnabledChange: (value: boolean) => void;
  onNoticeAmountChange: (value: string) => void;
  onNoticeUnitChange: (value: NoticeUnit) => void;
}

// Spec 12.1 item 7: "Sección Contrato con interruptores (permanencia, precio promocional,
// prueba gratuita, preaviso), todos apagados por defecto."
export default function ContractFields({
  commitmentEnabled,
  commitmentEndDate,
  earlyCancellationFee,
  onCommitmentEnabledChange,
  onCommitmentEndDateChange,
  onEarlyCancellationFeeChange,
  promoEnabled,
  promoEndDate,
  priceAfterPromo,
  onPromoEnabledChange,
  onPromoEndDateChange,
  onPriceAfterPromoChange,
  trialEnabled,
  trialEndDate,
  onTrialEnabledChange,
  onTrialEndDateChange,
  noticeEnabled,
  noticeAmount,
  noticeUnit,
  onNoticeEnabledChange,
  onNoticeAmountChange,
  onNoticeUnitChange,
}: ContractFieldsProps) {
  return (
    <div className={styles.section}>
      <p className={`${styles.label} label`}>Contrato</p>

      <label className={styles.checkboxRow}>
        <input type="checkbox" checked={commitmentEnabled} onChange={(event) => onCommitmentEnabledChange(event.target.checked)} />
        Permanencia
      </label>
      {commitmentEnabled && (
        <div className={styles.row}>
          <label className={styles.field}>
            <span className={styles.fieldLabel}>Fin de la permanencia</span>
            <input
              className={styles.input}
              type="date"
              value={commitmentEndDate}
              onChange={(event) => onCommitmentEndDateChange(event.target.value)}
            />
          </label>
          <label className={styles.field}>
            <span className={styles.fieldLabel}>Penalización por salir antes</span>
            <input
              className={styles.input}
              type="number"
              min={0}
              step="0.01"
              value={earlyCancellationFee}
              onChange={(event) => onEarlyCancellationFeeChange(event.target.value)}
            />
          </label>
        </div>
      )}

      <label className={styles.checkboxRow}>
        <input type="checkbox" checked={promoEnabled} onChange={(event) => onPromoEnabledChange(event.target.checked)} />
        Precio promocional
      </label>
      {promoEnabled && (
        <div className={styles.row}>
          <label className={styles.field}>
            <span className={styles.fieldLabel}>Fin de la promoción</span>
            <input
              className={styles.input}
              type="date"
              value={promoEndDate}
              onChange={(event) => onPromoEndDateChange(event.target.value)}
            />
          </label>
          <label className={styles.field}>
            <span className={styles.fieldLabel}>Precio tras la promoción</span>
            <input
              className={styles.input}
              type="number"
              min={0}
              step="0.01"
              value={priceAfterPromo}
              onChange={(event) => onPriceAfterPromoChange(event.target.value)}
            />
          </label>
        </div>
      )}

      <label className={styles.checkboxRow}>
        <input type="checkbox" checked={trialEnabled} onChange={(event) => onTrialEnabledChange(event.target.checked)} />
        Prueba gratuita
      </label>
      {trialEnabled && (
        <div className={styles.row}>
          <label className={styles.field}>
            <span className={styles.fieldLabel}>Fin de la prueba gratuita</span>
            <input
              className={styles.input}
              type="date"
              value={trialEndDate}
              onChange={(event) => onTrialEndDateChange(event.target.value)}
            />
          </label>
        </div>
      )}

      <label className={styles.checkboxRow}>
        <input type="checkbox" checked={noticeEnabled} onChange={(event) => onNoticeEnabledChange(event.target.checked)} />
        Preaviso para darte de baja
      </label>
      {noticeEnabled && (
        <div className={styles.row}>
          <label className={styles.field} style={{ flex: "0 1 90px" }}>
            <span className={styles.fieldLabel}>Cuánto</span>
            <input
              className={styles.input}
              type="number"
              min={1}
              max={365}
              value={noticeAmount}
              onChange={(event) => onNoticeAmountChange(event.target.value)}
            />
          </label>
          <label className={styles.field}>
            <span className={styles.fieldLabel}>Unidad</span>
            <select className={styles.select} value={noticeUnit} onChange={(event) => onNoticeUnitChange(event.target.value as NoticeUnit)}>
              {ALL_NOTICE_UNITS.map((unit) => (
                <option key={unit} value={unit}>
                  {NOTICE_UNIT_LABELS[unit]}
                </option>
              ))}
            </select>
          </label>
        </div>
      )}
    </div>
  );
}
