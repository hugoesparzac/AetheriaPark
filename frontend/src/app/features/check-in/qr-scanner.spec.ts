import { afterEach, vi } from 'vitest';
import { decodeQrFrame, QrDetector, QrScanner } from './qr-scanner';

describe('QrScanner', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
    Object.defineProperty(navigator, 'mediaDevices', {
      configurable: true,
      value: undefined,
    });
  });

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

  it('qrScanner_StopDuringPendingAcquisitionStopsLateStream', async () => {
    // Arrange
    let resolveStream: ((stream: MediaStream) => void) | undefined;
    const getUserMedia = vi.fn(
      () =>
        new Promise<MediaStream>((resolve) => {
          resolveStream = resolve;
        })
    );
    Object.defineProperty(navigator, 'mediaDevices', {
      configurable: true,
      value: { getUserMedia },
    });
    const track = { stop: vi.fn() };
    const stream = { getTracks: () => [track] } as unknown as MediaStream;
    const video = createVideo();
    const scanner = new QrScanner();

    // Act
    const startPromise = scanner.start(video, vi.fn());
    scanner.stop();
    resolveStream?.(stream);

    // Assert
    await expect(startPromise).resolves.toBe('stopped');
    expect(track.stop).toHaveBeenCalled();
    expect(video.srcObject).toBeNull();
  });

  it('qrScanner_SecondStartWinsAndFirstStreamIsStopped', async () => {
    // Arrange
    let resolveFirst: ((stream: MediaStream) => void) | undefined;
    let resolveSecond: ((stream: MediaStream) => void) | undefined;
    const getUserMedia = vi
      .fn()
      .mockReturnValueOnce(
        new Promise<MediaStream>((resolve) => {
          resolveFirst = resolve;
        })
      )
      .mockReturnValueOnce(
        new Promise<MediaStream>((resolve) => {
          resolveSecond = resolve;
        })
      );
    Object.defineProperty(navigator, 'mediaDevices', {
      configurable: true,
      value: { getUserMedia },
    });
    stubCanvas();
    vi.stubGlobal(
      'requestAnimationFrame',
      vi.fn(() => 1)
    );
    vi.stubGlobal('cancelAnimationFrame', vi.fn());
    const firstTrack = { stop: vi.fn() };
    const secondTrack = { stop: vi.fn() };
    const firstStream = { getTracks: () => [firstTrack] } as unknown as MediaStream;
    const secondStream = { getTracks: () => [secondTrack] } as unknown as MediaStream;
    const firstVideo = createVideo();
    const secondVideo = createVideo();
    const scanner = new QrScanner();

    // Act
    const firstStart = scanner.start(firstVideo, vi.fn());
    const secondStart = scanner.start(secondVideo, vi.fn());
    resolveFirst?.(firstStream);
    resolveSecond?.(secondStream);

    // Assert
    await expect(firstStart).resolves.toBe('stopped');
    await expect(secondStart).resolves.toBe('scanning');
    expect(firstTrack.stop).toHaveBeenCalled();
    expect(secondTrack.stop).not.toHaveBeenCalled();
    expect(firstVideo.srcObject).toBeNull();
    expect(secondVideo.srcObject).toBe(secondStream);
    scanner.stop();
    expect(secondTrack.stop).toHaveBeenCalled();
    expect(secondVideo.srcObject).toBeNull();
  });

  it('qrScanner_ClassifiesCameraErrors', async () => {
    // Arrange
    const getUserMedia = vi
      .fn()
      .mockRejectedValueOnce(new DOMException('denied', 'NotAllowedError'))
      .mockRejectedValueOnce(new DOMException('missing', 'NotFoundError'))
      .mockRejectedValueOnce(new Error('unexpected'));
    Object.defineProperty(navigator, 'mediaDevices', {
      configurable: true,
      value: { getUserMedia },
    });
    const scanner = new QrScanner();

    // Act
    const denied = await scanner.start(createVideo(), vi.fn());
    const unavailable = await scanner.start(createVideo(), vi.fn());
    const error = await scanner.start(createVideo(), vi.fn());

    // Assert
    expect(denied).toBe('denied');
    expect(unavailable).toBe('unavailable');
    expect(error).toBe('error');
  });

  it('qrScanner_KeepsScanningAfterDecoderFailure', async () => {
    // Arrange
    Object.defineProperty(navigator, 'mediaDevices', {
      configurable: true,
      value: {
        getUserMedia: vi.fn(async () => ({ getTracks: () => [] }) as unknown as MediaStream),
      },
    });
    stubCanvas();
    const requestAnimationFrame = vi.fn(() => 1);
    vi.stubGlobal('requestAnimationFrame', requestAnimationFrame);
    vi.stubGlobal('cancelAnimationFrame', vi.fn());
    const detect = vi.fn(async () => {
      throw new Error('decoder failure');
    });
    Object.defineProperty(globalThis, 'BarcodeDetector', {
      configurable: true,
      value: vi.fn(function () {
        return { detect };
      }),
    });
    const onDecode = vi.fn();
    const scanner = new QrScanner();
    const video = createVideo({ readyState: 2, videoWidth: 10, videoHeight: 10 });

    // Act
    const result = await scanner.start(video, onDecode);
    await vi.waitFor(() => expect(requestAnimationFrame).toHaveBeenCalled());

    // Assert
    expect(result).toBe('scanning');
    expect(detect).toHaveBeenCalled();
    expect(onDecode).not.toHaveBeenCalled();
    scanner.stop();
  });
});

function createVideo(
  attributes: Partial<Pick<HTMLVideoElement, 'readyState' | 'videoWidth' | 'videoHeight'>> = {}
): HTMLVideoElement {
  return {
    srcObject: null,
    play: vi.fn(async () => undefined),
    setAttribute: vi.fn(),
    readyState: attributes.readyState ?? 0,
    videoWidth: attributes.videoWidth ?? 0,
    videoHeight: attributes.videoHeight ?? 0,
  } as unknown as HTMLVideoElement;
}

function stubCanvas(): void {
  const context = {
    drawImage: vi.fn(),
    getImageData: vi.fn(
      () =>
        ({
          data: new Uint8ClampedArray(4),
          width: 1,
          height: 1,
        }) as unknown as ImageData
    ),
  };
  const canvas = {
    width: 0,
    height: 0,
    getContext: vi.fn(() => context),
  } as unknown as HTMLCanvasElement;
  vi.spyOn(document, 'createElement').mockReturnValue(canvas as unknown as HTMLElement);
}
