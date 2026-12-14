import { z } from 'zod';

// without this, Zod tests whether eval is allowed by calling new Function, which the Content-Security-Policy reports as a violation
z.config({ jitless: true });
