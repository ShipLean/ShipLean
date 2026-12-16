import { attachmentTestIds as ids } from '../testIds';

// The mock's "can't play" panel (attachment-video-error.*.png). It stays dark in both themes, like the stage.
export function CannotPlay({ src, name }: { src: string; name: string }) {
  return (
    <div
      data-testid={ids.videoCannotPlay}
      role="alert"
      className="absolute inset-0 z-10 grid place-content-center justify-items-center gap-2.5 bg-[#151a22] p-5 text-center text-white"
    >
      <span
        aria-hidden="true"
        className="grid size-11 place-items-center rounded-full bg-white/10 text-xl"
      >
        ⊘
      </span>
      <h2 className="m-0 text-[length:var(--text-md)] font-semibold">
        This browser can&apos;t play this video
      </h2>
      <p className="m-0 max-w-[46ch] text-[length:var(--text-sm)] leading-normal text-[#b8c0cc]">
        It may use a format your browser doesn&apos;t support, such as HEVC (H.265) from an iPhone.
        Download it to watch it in a video app, or re-export it as H.264 MP4.
      </p>
      <a
        data-testid={ids.videoCannotPlayDownload}
        href={src}
        download={name}
        className="btn-signal mt-1 no-underline"
      >
        Download {name}
      </a>
    </div>
  );
}
