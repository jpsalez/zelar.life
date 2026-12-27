import type { ReactNode } from 'react'
import type { Role } from '../../../api/care.ts'
import Segmented from '../../../components/Segmented.tsx'
import CheckRow from './CheckRow.tsx'
import { describeAbilities, toRoles } from './format.ts'
import styles from './Patient.module.css'

type RoleFieldsProps = {
  roles: Role[]
  onChange: (roles: Role[]) => void
  children?: ReactNode // os campos do convite, entre as duas escolhas
}

// Quem é a pessoa e se ela organiza o cuidado: no convite e no detalhe.
export default function RoleFields({
  roles,
  onChange,
  children,
}: RoleFieldsProps) {
  const family = roles.includes('family')
  const organizes = roles.includes('responsible')

  return (
    <>
      <div className={styles.who}>
        <span className="label" aria-hidden>
          Quem é?
        </span>
        <Segmented
          label="Quem é?"
          options={[
            { value: 'family', label: 'Da família' },
            { value: 'professional', label: 'Profissional' },
          ]}
          value={family ? 'family' : 'professional'}
          onChange={(value) => onChange(toRoles(value === 'family', organizes))}
        />
      </div>
      {children}
      <CheckRow
        title="Também organiza o cuidado"
        text="Monta a escala, edita o plano e convida pessoas"
        checked={organizes}
        onChange={(checked) => onChange(toRoles(family, checked))}
      />
      <p className={styles.soft}>Vai poder {describeAbilities(roles)}.</p>
    </>
  )
}
