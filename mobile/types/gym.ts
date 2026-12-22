export type GymVideo = {
  id: string;
  title: string;
  category: string;
  tags: string[];
  difficulty: string;
  durationSec: number;
  description: string;
  fileName: string;
  fileSizeBytes: number;
  createdAt: string;
  updatedAt: string;
};

export type GymVideoPatch = {
  title?: string;
  category?: string;
  tags?: string[];
  difficulty?: string;
  durationSec?: number;
  description?: string;
};

export type GymVideoUpload = {
  uri: string;
  fileName: string;
  mimeType?: string;
  title: string;
  category: string;
  tags: string;
  difficulty: string;
  durationSec: number;
  description: string;
};
