import React, {useState, useRef} from 'react';

interface ZoomableDiagramProps {
  title?: string;
  children: React.ReactNode;
}

export default function ZoomableDiagram({
  title = 'Architecture Diagram',
  children,
}: ZoomableDiagramProps): React.ReactElement {
  const [scale, setScale] = useState<number>(1);
  const [offset, setOffset] = useState<{x: number; y: number}>({x: 0, y: 0});
  const [isDragging, setIsDragging] = useState<boolean>(false);
  const [isFullscreen, setIsFullscreen] = useState<boolean>(false);
  const dragStartRef = useRef<{x: number; y: number}>({x: 0, y: 0});

  const handleMouseDown = (e: React.MouseEvent<HTMLDivElement>): void => {
    setIsDragging(true);
    dragStartRef.current = {x: e.clientX - offset.x, y: e.clientY - offset.y};
  };

  const handleMouseMove = (e: React.MouseEvent<HTMLDivElement>): void => {
    if (!isDragging) return;
    setOffset({
      x: e.clientX - dragStartRef.current.x,
      y: e.clientY - dragStartRef.current.y,
    });
  };

  const handleMouseUp = (): void => {
    setIsDragging(false);
  };

  const resetView = (): void => {
    setScale(1);
    setOffset({x: 0, y: 0});
  };

  return (
    <div
      style={
        isFullscreen
          ? {
              position: 'fixed',
              inset: 0,
              zIndex: 9999,
              background: 'var(--ifm-background-color)',
              padding: '1.25rem',
              display: 'flex',
              flexDirection: 'column',
            }
          : {
              border: '1px solid var(--ifm-color-emphasis-300)',
              borderRadius: '10px',
              marginBottom: '1.5rem',
              overflow: 'hidden',
              background: 'var(--ifm-background-surface-color)',
            }
      }>
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          padding: '0.6rem 1rem',
          borderBottom: '1px solid var(--ifm-color-emphasis-200)',
          flexWrap: 'wrap',
          gap: '0.5rem',
        }}>
        <span style={{fontWeight: 600, fontSize: '0.9rem'}}>{title} (Drag to pan, buttons to zoom)</span>
        <div style={{display: 'flex', gap: '0.4rem'}}>
          <button type="button" onClick={() => setScale((s) => Math.min(2.5, Number((s + 0.2).toFixed(2))))} style={{cursor: 'pointer', padding: '0.2rem 0.55rem'}}>
            Zoom +
          </button>
          <button type="button" onClick={() => setScale((s) => Math.max(0.5, Number((s - 0.2).toFixed(2))))} style={{cursor: 'pointer', padding: '0.2rem 0.55rem'}}>
            Zoom -
          </button>
          <button type="button" onClick={resetView} style={{cursor: 'pointer', padding: '0.2rem 0.55rem'}}>
            Reset ({Math.round(scale * 100)}%)
          </button>
          <button type="button" onClick={() => setIsFullscreen((f) => !f)} style={{cursor: 'pointer', padding: '0.2rem 0.55rem'}}>
            {isFullscreen ? 'Exit Fullscreen' : 'Fullscreen'}
          </button>
        </div>
      </div>

      <div
        onMouseDown={handleMouseDown}
        onMouseMove={handleMouseMove}
        onMouseUp={handleMouseUp}
        onMouseLeave={handleMouseUp}
        style={{
          flex: 1,
          minHeight: isFullscreen ? '80vh' : '340px',
          overflow: 'hidden',
          cursor: isDragging ? 'grabbing' : 'grab',
          padding: '1rem',
          userSelect: 'none',
        }}>
        <div
          style={{
            transform: `translate(${offset.x}px, ${offset.y}px) scale(${scale})`,
            transformOrigin: 'center top',
            transition: isDragging ? 'none' : 'transform 0.12s ease-out',
          }}>
          {children}
        </div>
      </div>
    </div>
  );
}