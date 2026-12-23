import type { Role } from '../../../api/care.ts'
import CheckRow from './CheckRow.tsx'
import { ROLE_CHOICES } from './format.ts'
import styles from './Patient.module.css'

type RoleChecksProps = {
  roles: Role[]
  onChange: (roles: Role[]) => void
}

export default function RoleChecks({ roles, onChange }: RoleChecksProps) {
  return (
    <fieldset className={styles.checks}>
      <legend className="label">O que essa pessoa vai fazer?</legend>
      {ROLE_CHOICES.map(({ value, title, text }) => (
        <CheckRow
          key={value}
          title={title}
          text={text}
          checked={roles.includes(value)}
          onChange={(checked) =>
            onChange(
              checked
                ? [...roles, value]
                : roles.filter((role) => role !== value),
            )
          }
        />
      ))}
    </fieldset>
  )
}
