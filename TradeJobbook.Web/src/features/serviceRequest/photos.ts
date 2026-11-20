// Early, in-browser checks for chosen photos, so the administrator gets feedback straight away.
// They mirror the API's limits, but the API remains the authority: it repeats every check on submit,
// including a check of the file contents that only the server does.

/** Same limits as the backend (ServiceRequest.MaxAttachments and ServiceRequestAttachment.MaxFileSizeBytes). */
export const MAX_PHOTOS = 10
export const MAX_PHOTO_SIZE_BYTES = 10 * 1024 * 1024

const ALLOWED_TYPES = ['image/jpeg', 'image/png', 'image/heic']

/** Passed to <input type="file" accept>; the extensions help browsers that don't recognise HEIC. */
export const PHOTO_ACCEPT = 'image/jpeg,image/png,image/heic,.jpg,.jpeg,.png,.heic'

export interface AddPhotosResult {
  /** The full list after adding the accepted files. */
  photos: File[]
  /** One message per file that was not added. */
  rejections: string[]
}

/**
 * Some browsers (e.g. Chrome) give .heic files an empty type. The API decides by the declared type,
 * so such files are re-labelled as image/heic; the API still checks that the contents really are HEIC.
 */
function withRecognisedType(file: File): File {
  if (file.type === '' && file.name.toLowerCase().endsWith('.heic')) {
    return new File([file], file.name, { type: 'image/heic', lastModified: file.lastModified })
  }
  return file
}

function isSameFile(a: File, b: File): boolean {
  return a.name === b.name && a.size === b.size && a.lastModified === b.lastModified
}

/** Adds newly chosen files to the current list, rejecting any that break the limits. */
export function addPhotos(current: File[], chosen: File[]): AddPhotosResult {
  const photos = [...current]
  const rejections: string[] = []

  for (const original of chosen) {
    const file = withRecognisedType(original)

    if (!ALLOWED_TYPES.includes(file.type.toLowerCase())) {
      rejections.push(`Photo '${file.name}' has an unsupported type. Only JPEG, PNG, and HEIC photos are allowed.`)
    } else if (file.size > MAX_PHOTO_SIZE_BYTES) {
      rejections.push(`Photo '${file.name}' is larger than 10 MB.`)
    } else if (file.size === 0) {
      rejections.push(`Photo '${file.name}' is empty.`)
    } else if (photos.some((photo) => isSameFile(photo, file))) {
      rejections.push(`Photo '${file.name}' is already selected.`)
    } else if (photos.length >= MAX_PHOTOS) {
      rejections.push(`A service request can have at most ${MAX_PHOTOS} photos. '${file.name}' was not added.`)
    } else {
      photos.push(file)
    }
  }

  return { photos, rejections }
}

/** "JPEG", "PNG", or "HEIC" for display. */
export function photoTypeLabel(file: File): string {
  switch (file.type.toLowerCase()) {
    case 'image/jpeg':
      return 'JPEG'
    case 'image/png':
      return 'PNG'
    case 'image/heic':
      return 'HEIC'
    default:
      return 'File'
  }
}

/** "540 KB" or "2.3 MB". */
export function formatFileSize(bytes: number): string {
  if (bytes < 1024 * 1024) {
    return `${Math.max(1, Math.round(bytes / 1024))} KB`
  }
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}
