import { HttpClient, httpResource } from '@angular/common/http';
import { Injectable, computed, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Person } from './people.models';

@Injectable({ providedIn: 'root' })
export class PeopleStore {
  private readonly http = inject(HttpClient);
  private readonly resource = httpResource<Person[]>(() => '/api/people');

  readonly people = computed(() => (this.resource.hasValue() ? this.resource.value() : []));
  readonly loading = this.resource.isLoading;
  readonly failed = computed(() => this.resource.error() !== undefined);
  readonly names = computed(() => this.people().flatMap((person) => person.name ?? []));

  reload(): void {
    this.resource.reload();
  }

  // Fails with status 409 when someone else has this name, unless both must become one person. Returns the id of the
  // person that has the name now.
  async setName(personId: number, name: string, joinExisting: boolean): Promise<number> {
    const url = `/api/people/${personId}/name`;
    const person = await firstValueFrom(this.http.put<{ id: number }>(url, { name, joinExisting }));
    this.reload();
    return person.id;
  }

  async removeName(personId: number): Promise<void> {
    await firstValueFrom(this.http.delete(`/api/people/${personId}/name`));
    this.reload();
  }

  // Without a name, the faces become a new person.
  async moveFaces(faceIds: number[], name: string | null): Promise<void> {
    await firstValueFrom(this.http.post('/api/faces/move', { faceIds, name }));
    this.reload();
  }
}
