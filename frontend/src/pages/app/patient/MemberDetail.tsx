import { Phone } from 'lucide-react'
import { useState } from 'react'
import { useNavigate } from 'react-router'
import {
  isLastResponsible,
  leaveCare,
  type Member,
  removeMember,
  updateMemberRoles,
} from '../../../api/people.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useAppContext } from '../useAppContext.ts'
import { describeRoles, telHref } from './format.ts'
import styles from './Patient.module.css'
import RoleChecks from './RoleChecks.tsx'

type MemberDetailProps = {
  member: Member
  team: Member[]
  shifts: string[]
  showShifts: boolean
  onChanged: () => void
}

const SHOWN_SHIFTS = 3

export default function MemberDetail({
  member,
  team,
  shifts,
  showShifts,
  onChanged,
}: MemberDetailProps) {
  const { patient, patients, selectPatient, activeShift, refreshShift } =
    useAppContext()
  const navigate = useNavigate()
  const [roles, setRoles] = useState(member.roles)
  // A confirmação aberta: tirar o acesso ou trocar o que a pessoa faz.
  const [confirming, setConfirming] = useState<'remove' | 'roles' | null>(null)
  const canEdit = patient.role === 'responsible'
  const stopsOrganizing =
    member.isYou &&
    member.roles.includes('responsible') &&
    !roles.includes('responsible')
  const changed = [...roles].sort().join() !== [...member.roles].sort().join()
  const losesShifts =
    member.roles.includes('caregiver') &&
    !roles.includes('caregiver') &&
    shifts.length > 0

  const save = useAction(async () => {
    await updateMemberRoles(patient.id, member.id, roles)
    onChanged()
  })
  const remove = useAction(async () => {
    if (!member.isYou) {
      await removeMember(patient.id, member.id)
      onChanged()
      return
    }
    await leaveCare(patient.id)
    // O servidor encerra o turno de quem sai.
    refreshShift()
    const other = patients.find(({ id }) => id !== patient.id)
    if (other) selectPatient(other.id)
    navigate('/pacientes')
  })

  const shiftList = (
    <ul className={styles.shifts}>
      {shifts.slice(0, SHOWN_SHIFTS).map((shift) => (
        <li key={shift}>{shift}</li>
      ))}
      {shifts.length > SHOWN_SHIFTS && (
        <li>e mais {shifts.length - SHOWN_SHIFTS} em duas semanas</li>
      )}
    </ul>
  )

  if (confirming) {
    const removing = confirming === 'remove'
    const action = removing ? remove : save
    const consequence = member.isYou
      ? `Você deixa de ver tudo sobre ${patient.name} na hora. Os registros que você fez continuam com o seu nome.`
      : `${member.name} deixa de ver tudo sobre ${patient.name} na hora. Os registros antigos continuam com o nome de ${member.name}.`
    return (
      <div className={styles.detail}>
        {removing && <p>{consequence}</p>}
        {removing && member.isYou && activeShift?.patientId === patient.id && (
          <p>O seu turno com {patient.name} é encerrado.</p>
        )}
        {!removing && stopsOrganizing && (
          <p>
            Você deixa de organizar o cuidado de {patient.name}: não vai mais
            convidar pessoas nem editar a ficha e o plano.
          </p>
        )}
        {(removing || losesShifts) && shifts.length > 0 && (
          <>
            <p>Estes plantões ficam sem ninguém:</p>
            {shiftList}
          </>
        )}
        <FormError message={action.error} />
        <button
          type="button"
          className="button"
          disabled={action.pending}
          onClick={action.run}
        >
          {!removing && 'Salvar mesmo assim'}
          {removing && (member.isYou ? 'Sair do cuidado' : 'Remover acesso')}
        </button>
        <button
          type="button"
          className="button button-secondary"
          onClick={() => setConfirming(null)}
        >
          Voltar
        </button>
      </div>
    )
  }

  return (
    <div className={styles.detail}>
      <p className={styles.soft}>
        {member.relation} · {member.phone}
      </p>
      {!member.isYou && (
        <a href={telHref(member.phone)} className="button button-secondary">
          <Phone size={20} aria-hidden />
          Ligar
        </a>
      )}
      {canEdit ? (
        <RoleChecks roles={roles} onChange={setRoles} />
      ) : (
        <p>{describeRoles(member.roles)}</p>
      )}
      {canEdit && changed && (
        <>
          <FormError message={save.error} />
          <button
            type="button"
            className="button"
            disabled={save.pending}
            onClick={() =>
              losesShifts || stopsOrganizing
                ? setConfirming('roles')
                : save.run()
            }
          >
            Salvar
          </button>
        </>
      )}
      {showShifts && shifts.length > 0 && (
        <div>
          <p className="label">Próximos plantões</p>
          {shiftList}
        </div>
      )}
      {member.isYou && isLastResponsible(member, team) && (
        <p className={styles.soft}>
          Você é a única pessoa que organiza o cuidado, por isso não pode sair.
          Passe essa função a outra pessoa ou exclua o paciente.
        </p>
      )}
      {(member.isYou ? !isLastResponsible(member, team) : canEdit) && (
        <button
          type="button"
          className={styles.textButton}
          onClick={() => setConfirming('remove')}
        >
          {member.isYou ? 'Sair do cuidado' : 'Remover acesso'}
        </button>
      )}
    </div>
  )
}
