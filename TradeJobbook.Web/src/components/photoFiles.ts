/** Browsers can show JPEG and PNG; HEIC (iPhone) photos are offered as a link to open instead. */
export function isDisplayablePhoto(contentType: string): boolean {
  return contentType === 'image/jpeg' || contentType === 'image/png'
}
