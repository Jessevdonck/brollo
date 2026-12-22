import { Routes } from '@angular/router';
import { PeoplePage } from './people/people-page';
import { PersonPage } from './people/person-page';
import { SearchPage } from './search/search-page';

export const routes: Routes = [
  { path: '', component: SearchPage },
  { path: 'people', component: PeoplePage },
  { path: 'people/:id', component: PersonPage },
  { path: '**', redirectTo: '' },
];
