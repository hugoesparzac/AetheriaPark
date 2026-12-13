import { Injectable } from '@angular/core';
import jsQR from 'jsqr';

export type QrScannerStartResult = 'scanning' | 'denied' | 'unavailable' | 'error' | 'stopped';

const DecodeMaxEdge = 640;

export interface QrDetector {
  detect(source: ImageData): Promise<readonly { rawValue?: string }[]>;
}

type BarcodeDetectorConstructor = new (options?: { formats?: string[] }) => QrDetector;

export function getNativeQrDetector(): QrDetector | null {
  const globalScope = globalThis as typeof globalThis & {
    BarcodeDetector?: BarcodeDetectorConstructor;
  };
  const Detector = globalScope.BarcodeDetector;
  return typeof Detector === 'function' ? new Detector({ formats: ['qr_code'] }) : null;
}

export type QrFrameDecoder = (
  data: Uint8ClampedArray,
  width: number,
  height: number
) => string | null;

export async function decodeQrFrame(
  imageData: ImageData,
  detector: QrDetector | null = getNativeQrDetector(),
  decodeFrame: QrFrameDecoder = decodeWithJsQr
): Promise<string | null> {
  if (detector) {
    const codes = await detector.detect(imageData);
    return codes.find((code) => code.rawValue)?.rawValue ?? null;
  }

  return decodeFrame(imageData.data, imageData.width, imageData.height);
}

function decodeWithJsQr(data: Uint8ClampedArray, width: number, height: number): string | null {
  return jsQR(data, width, height)?.data ?? null;
}

@Injectable({ providedIn: 'root' })
export class QrScanner {
  private stream: MediaStream | null = null;
  private frameHandle: number | null = null;
  private canvas: HTMLCanvasElement | null = null;
  private video: HTMLVideoElement | null = null;
  private stopped = true;
  private startAttempt = 0;

  async start(
    video: HTMLVideoElement,
    onDecode: (value: string) => void
  ): Promise<QrScannerStartResult> {
    const attempt = ++this.startAttempt;
    this.stopInternal();
    if (!navigator.mediaDevices?.getUserMedia) {
      return 'unavailable';
    }

    let stream: MediaStream;
    try {
      stream = await navigator.mediaDevices.getUserMedia({
        video: { facingMode: 'environment' },
        audio: false,
      });
    } catch (error) {
      return classifyCameraError(error);
    }

    if (attempt !== this.startAttempt) {
      stream.getTracks().forEach((track) => track.stop());
      return 'stopped';
    }

    this.stream = stream;
    this.video = video;
    video.srcObject = stream;
    video.setAttribute('playsinline', '');
    try {
      await video.play();
    } catch {
      this.stopInternal();
      return 'error';
    }

    if (attempt !== this.startAttempt) {
      this.stopInternal();
      return 'stopped';
    }

    const canvas = document.createElement('canvas');
    const context = canvas.getContext('2d', { willReadFrequently: true });
    if (!context) {
      this.stopInternal();
      return 'unavailable';
    }

    this.canvas = canvas;
    this.stopped = false;
    let detector: QrDetector | null = null;
    try {
      detector = getNativeQrDetector();
    } catch {
      detector = null;
    }

    const scan = async (): Promise<void> => {
      if (this.stopped || attempt !== this.startAttempt) {
        return;
      }

      try {
        if (video.readyState >= 2 && video.videoWidth > 0 && video.videoHeight > 0) {
          const scale = Math.min(1, DecodeMaxEdge / Math.max(video.videoWidth, video.videoHeight));
          canvas.width = Math.max(1, Math.round(video.videoWidth * scale));
          canvas.height = Math.max(1, Math.round(video.videoHeight * scale));
          context.drawImage(video, 0, 0, canvas.width, canvas.height);
          const imageData = context.getImageData(0, 0, canvas.width, canvas.height);
          const value = await decodeQrFrame(imageData, detector);
          if (value && !this.stopped && attempt === this.startAttempt) {
            onDecode(value);
          }
        }
      } catch {
        // Keep scanning after a transient frame/decoder failure.
      }

      if (!this.stopped && attempt === this.startAttempt) {
        this.frameHandle = requestAnimationFrame(() => void scan());
      }
    };

    void scan();
    return 'scanning';
  }

  stop(): void {
    this.startAttempt++;
    this.stopInternal();
  }

  private stopInternal(): void {
    this.stopped = true;
    if (this.frameHandle !== null) {
      cancelAnimationFrame(this.frameHandle);
      this.frameHandle = null;
    }

    this.stream?.getTracks().forEach((track) => track.stop());
    this.stream = null;
    if (this.video) {
      this.video.srcObject = null;
      this.video = null;
    }

    this.canvas = null;
  }
}

function classifyCameraError(error: unknown): QrScannerStartResult {
  if (error instanceof DOMException) {
    if (error.name === 'NotAllowedError' || error.name === 'SecurityError') {
      return 'denied';
    }

    if (
      error.name === 'NotFoundError' ||
      error.name === 'NotReadableError' ||
      error.name === 'OverconstrainedError'
    ) {
      return 'unavailable';
    }
  }

  return 'error';
}
