import photo from '../../assets/login-photo.jpg'
import { HOUSE } from './house.ts'
import styles from './HousePhoto.module.css'

export default function HousePhoto() {
  return (
    <div className={styles.scene} aria-hidden>
      <span className={styles.sun} />
      <svg viewBox="0 0 935 953" className={styles.house}>
        <clipPath id="house">
          <path d={HOUSE} />
        </clipPath>
        <image
          href={photo}
          y="-260"
          width="935"
          height="1403"
          clipPath="url(#house)"
        />
      </svg>
    </div>
  )
}
