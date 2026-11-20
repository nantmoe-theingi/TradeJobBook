import { useRef, useState } from 'react'
import type { ChangeEvent } from 'react'
import { PhotoPreview } from './PhotoPreview.tsx'
import { MAX_PHOTOS, PHOTO_ACCEPT, addPhotos, formatFileSize, photoTypeLabel } from './photos.ts'

interface PhotosStepProps {
  photos: File[]
  onChange: (photos: File[]) => void
}

/**
 * Scenario 1, step 8: optionally choose supporting photos. The files stay in the browser
 * until the request is submitted; nothing is uploaded here.
 */
export function PhotosStep({ photos, onChange }: PhotosStepProps) {
  const fileInput = useRef<HTMLInputElement>(null)
  const [rejections, setRejections] = useState<string[]>([])

  const limitReached = photos.length >= MAX_PHOTOS

  function handleFilesChosen(event: ChangeEvent<HTMLInputElement>) {
    const chosen = Array.from(event.target.files ?? [])

    // Clear the input so the same file can be chosen again later (e.g. after removing it).
    event.target.value = ''

    if (chosen.length === 0) {
      return
    }

    const result = addPhotos(photos, chosen)
    setRejections(result.rejections)
    onChange(result.photos)
  }

  function removePhoto(index: number) {
    setRejections([])
    onChange(photos.filter((_, i) => i !== index))
  }

  return (
    <div className="card">
      <p className="field-hint">
        Optional. Up to {MAX_PHOTOS} photos in JPEG, PNG, or HEIC format, up to 10 MB each.
      </p>

      <input
        ref={fileInput}
        id="photo-input"
        type="file"
        accept={PHOTO_ACCEPT}
        multiple
        className="visually-hidden"
        onChange={handleFilesChosen}
        tabIndex={-1}
        aria-hidden="true"
      />

      <div className="actions">
        <button type="button" className="button button-secondary" onClick={() => fileInput.current?.click()} disabled={limitReached}>
          {photos.length === 0 ? 'Choose photos' : 'Add more photos'}
        </button>
        <span className="status-text" aria-live="polite">
          {photos.length} of {MAX_PHOTOS} photos selected
          {limitReached && ' (limit reached)'}
        </span>
      </div>

      {rejections.length > 0 && (
        <div className="error-message" role="alert">
          {rejections.length === 1 ? (
            rejections[0]
          ) : (
            <>
              Some files were not added:
              <ul className="error-list">
                {rejections.map((message) => (
                  <li key={message}>{message}</li>
                ))}
              </ul>
            </>
          )}
        </div>
      )}

      {photos.length > 0 && (
        <ul className="result-list" aria-label="Selected photos">
          {photos.map((photo, index) => (
            <li key={`${index}-${photo.name}-${photo.lastModified}`} className="photo-item">
              <PhotoPreview file={photo} />
              <span className="photo-details">
                <span className="result-name">{photo.name}</span>
                <span className="result-detail">
                  {photoTypeLabel(photo)} · {formatFileSize(photo.size)}
                </span>
              </span>
              <button
                type="button"
                className="button button-secondary"
                onClick={() => removePhoto(index)}
                aria-label={`Remove ${photo.name}`}
              >
                Remove
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
