import { useEffect, useRef } from 'react'
import { photoTypeLabel } from './photos.ts'

const PREVIEWABLE_TYPES = ['image/jpeg', 'image/png']

interface PhotoPreviewProps {
  file: File
}

/** A thumbnail for a JPEG or PNG photo, or a file icon for HEIC (which most browsers cannot display). */
export function PhotoPreview({ file }: PhotoPreviewProps) {
  if (!PREVIEWABLE_TYPES.includes(file.type.toLowerCase())) {
    return <FileIcon label={photoTypeLabel(file)} />
  }

  // Keyed by the file so a different file always gets a fresh thumbnail and preview URL.
  return <ImageThumbnail key={`${file.name}-${file.size}-${file.lastModified}`} file={file} />
}

function ImageThumbnail({ file }: PhotoPreviewProps) {
  const image = useRef<HTMLImageElement>(null)

  useEffect(() => {
    // A temporary browser URL pointing at the file in memory. It must be released when no longer
    // shown, or the browser keeps the file's data until the page is closed.
    const previewUrl = URL.createObjectURL(file)

    if (image.current) {
      image.current.src = previewUrl
    }

    // Runs when the photo is removed, the step is left, or a different file is shown.
    return () => URL.revokeObjectURL(previewUrl)
  }, [file])

  // The file name is shown next to the thumbnail, so the image itself is decorative.
  return <img ref={image} className="photo-thumbnail" alt="" />
}

function FileIcon({ label }: { label: string }) {
  return (
    <span className="photo-thumbnail file-icon" aria-hidden="true">
      <svg viewBox="0 0 24 24" width="28" height="28" fill="none" stroke="currentColor" strokeWidth="1.5">
        <path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z" strokeLinejoin="round" />
        <path d="M14 3v5h5" strokeLinejoin="round" />
      </svg>
      <span className="file-icon-label">{label}</span>
    </span>
  )
}
