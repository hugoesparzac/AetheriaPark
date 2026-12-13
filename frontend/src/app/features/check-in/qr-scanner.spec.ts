import { vi } from 'vitest';
import { decodeQrFrame, QrDetector } from './qr-scanner';

describe('QrScanner', () => {
  it('qrScanner_UsesNativeDetectorAndFallsBackToFrameDecoder', async () => {
    // Arrange
    const frame = {
      data: new Uint8ClampedArray([0, 0, 0, 255]),
      width: 1,
      height: 1,
    } as unknown as ImageData;
    const detect = vi.fn(async () => [{ rawValue: 'AP-NATIVE' }]);
    const detector: QrDetector = { detect };
    const fallback = vi.fn(() => 'AP-FALLBACK');

    // Act
    const nativeValue = await decodeQrFrame(frame, detector);
    const fallbackValue = await decodeQrFrame(frame, null, fallback);

    // Assert
    expect(nativeValue).toBe('AP-NATIVE');
    expect(detect).toHaveBeenCalledWith(frame);
    expect(fallbackValue).toBe('AP-FALLBACK');
    expect(fallback).toHaveBeenCalledWith(frame.data, 1, 1);
  });
});
