import { ChevronRight, Phone } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { describeWho } from '../../../api/care.ts'
import {
  isLastResponsible,
  leaveCare,
  type Member,
  removeMember,
  updateMemberRoles,
} from '../../../api/people.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Care.module.css'
import { formatShift, telHref } from './format.ts'
import patientStyles from './Patient.module.css'
import RoleFields from './RoleFields.tsx'

type MemberDetailProps = {
  member: Member
  team: Member[]
  shifts: ReturnType<typeof formatShift>[]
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
  const isDesktop = useIsDesktop()
  const [roles, setRoles] = useState(member.roles)
  const [editingRoles, setEditingRoles] = useState(false)
  // A confirmação aberta: tirar o acesso ou trocar o que a pessoa faz.
  const [confirming, setConfirming] = useState<'remove' | 'roles' | null>(null)
  const canEdit = patient.role === 'responsible'
  const stopsOrganizing =
    member.isYou &&
    member.roles.includes('responsible') &&
    !roles.includes('responsible')
  const changed = [...roles].sort().join() !== [...member.roles].sort().join()

  const save = useAction(async () => {
    await updateMemberRoles(patient.id, member.id, roles)
    setConfirming(null)
    setEditingRoles(false)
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
      {shifts.slice(0, SHOWN_SHIFTS).map(({ day, hours }) => (
        <li key={day + hours}>
          <span>{day}</span>
          <span>{hours}</span>
        </li>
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
      <div className={patientStyles.detail}>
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
        {removing && shifts.length > 0 && (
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

  const role = (
    <>
      <span>Quem é</span>
      <strong>{describeWho(member.roles)}</strong>
    </>
  )

  return (
    <div className={styles.detail}>
      <ul className={styles.facts}>
        <li>
          <span>Celular</span>
          <strong>{member.phone}</strong>
          {!member.isYou && (
            <a
              href={telHref(member.phone)}
              className={styles.call}
              aria-label={`Ligar para ${member.name}`}
            >
              <Phone size={20} aria-hidden />
            </a>
          )}
        </li>
        <li>
          {canEdit ? (
            <button
              type="button"
              className={styles.role}
              aria-expanded={editingRoles}
              onClick={() => {
                setRoles(member.roles)
                setEditingRoles(!editingRoles)
              }}
            >
              {role}
              {isDesktop ? (
                <span className={`text-action ${styles.change}`}>
                  {editingRoles ? 'Fechar' : 'Mudar'}
                </span>
              ) : (
                <ChevronRight size={20} aria-hidden />
              )}
            </button>
          ) : (
            role
          )}
        </li>
      </ul>
      {editingRoles && <RoleFields roles={roles} onChange={setRoles} />}
      {editingRoles && changed && (
        <>
          <FormError message={save.error} />
          <button
            type="button"
            className="button"
            disabled={save.pending}
            onClick={() =>
              stopsOrganizing ? setConfirming('roles') : save.run()
            }
          >
            Salvar
          </button>
        </>
      )}
      {showShifts && (canEdit || shifts.length > 0) && (
        <div>
          <div className={styles.shiftsHead}>
            <h3>Próximos plantões</h3>
            <Link
              to="/escala"
              // A Escala já abre o turno novo com esta pessoa.
              state={canEdit ? { caregiverId: member.id } : undefined}
              className="text-action"
            >
              {canEdit ? 'Marcar plantão' : 'Ver escala'}
            </Link>
          </div>
          {shifts.length > 0 ? (
            shiftList
          ) : (
            <p className={patientStyles.soft}>Nenhum plantão marcado.</p>
          )}
        </div>
      )}
      {member.isYou && isLastResponsible(member, team) && (
        <p className={patientStyles.soft}>
          Você é a única pessoa que organiza o cuidado, por isso não pode sair.
          Passe essa função a outra pessoa ou exclua o paciente.
        </p>
      )}
      {(member.isYou ? !isLastResponsible(member, team) : canEdit) && (
        <button
          type="button"
          className={`text-action ${styles.remove}`}
          onClick={() => setConfirming('remove')}
        >
          {member.isYou ? 'Sair do cuidado' : 'Remover acesso'}
        </button>
      )}
    </div>
  )
}
